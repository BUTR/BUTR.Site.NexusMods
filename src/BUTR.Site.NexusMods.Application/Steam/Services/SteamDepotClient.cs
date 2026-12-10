using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Parsing.Contracts;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SteamKit2;
using SteamKit2.Authentication;
using SteamKit2.CDN;

using System.Collections.Concurrent;

using CDNServer = SteamKit2.CDN.Server;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

[SingletonService<ISteamDepotClient>]
internal sealed class SteamDepotClient : ISteamDepotClient, IDisposable
{
    private static readonly TimeSpan LogonTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan AuthFailureCooldown = TimeSpan.FromMinutes(15);

    private readonly SteamDepotOptions _options;
    private readonly ILogger _logger;

    private readonly SteamClient _steamClient;
    private readonly CallbackManager _callbackManager;
    private readonly SteamUser _steamUser;
    private readonly SteamApps _steamApps;
    private readonly SteamContent _steamContent;

    private readonly SemaphoreSlim _logonLock = new(1, 1);
    private readonly ConcurrentDictionary<uint, byte[]> _depotKeys = new();

    // Pump-only: the logon attempt that callbacks currently belong to.
    private TaskCompletionSource<EResult>? _logonTcs;
    private volatile bool _loggedOn;
    private int _session;
    private Exception? _authFailure;
    private DateTimeOffset _authFailureUntil;
    private string? _refreshToken;
    private uint _cellId;
    private IReadOnlyCollection<CDNServer>? _servers;
    private Task? _pumpTask;
    private CancellationTokenSource? _pumpCts;

    public bool IsConfigured => !string.IsNullOrEmpty(_options.Username) && !string.IsNullOrEmpty(_options.Password);

    public SteamDepotClient(IOptions<SteamDepotOptions> options, ILogger<SteamDepotClient> logger)
    {
        _options = options.Value;
        _logger = logger;

        _steamClient = new SteamClient();
        _callbackManager = new CallbackManager(_steamClient);
        _steamUser = _steamClient.GetHandler<SteamUser>()!;
        _steamApps = _steamClient.GetHandler<SteamApps>()!;
        _steamContent = _steamClient.GetHandler<SteamContent>()!;

        _callbackManager.Subscribe<LogonAttemptCallback>(OnLogonAttempt);
        _callbackManager.Subscribe<SteamClient.ConnectedCallback>(OnConnected);
        _callbackManager.Subscribe<SteamClient.DisconnectedCallback>(OnDisconnected);
        _callbackManager.Subscribe<SteamUser.LoggedOnCallback>(OnLoggedOn);
    }

    private bool IsSessionUp => _loggedOn && _steamClient.IsConnected;

    public async Task<SteamDepotGrant> GetWorkshopGrantAsync(uint appId, ulong manifestId, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("No Steam depot account is configured (SteamDepot options).");

        var depotId = appId;
        var (depotKey, manifestRequestCode) = await WithSessionAsync(async () =>
        {
            var key = await GetDepotKeyAsync(depotId, appId);
            var code = await _steamContent.GetManifestRequestCode(depotId, appId, manifestId, "public");
            return (key, code);
        }, ct);
        var servers = await GetServersAsync(ct);

        if (manifestRequestCode == 0)
            throw new InvalidOperationException($"Manifest request code denied for app {appId} manifest {manifestId} — does the depot account own the app?");

        // The parsing service only downloads over HTTPS; some CDN host families serve HTTP only.
        var httpsServers = servers
            .Where(x => x.Protocol == CDNServer.ConnectionProtocol.HTTPS && !x.UseAsProxy && !string.IsNullOrEmpty(x.VHost))
            .Where(x => x.AllowedAppIds.Length == 0 || x.AllowedAppIds.Contains(appId))
            .Select(x => new UriBuilder(Uri.UriSchemeHttps, x.VHost, x.Port).Uri.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(SteamWorkshopParseRequest.MaxServers)
            .ToArray();
        if (httpsServers.Length == 0)
        {
            _servers = null;
            throw new SteamDepotUnavailableException($"None of the {servers.Count} Steam content servers serves app {appId} over HTTPS.");
        }

        return new SteamDepotGrant(depotId, manifestId, manifestRequestCode, depotKey, httpsServers);
    }

    // A dead CM connection is never this item's failure: one fresh logon, then the run stops without burning retries.
    private async Task<T> WithSessionAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        var session = await EnsureLoggedOnAsync(ct);
        try
        {
            return await action();
        }
        catch (Exception e) when (IsDeadSession(e, ct))
        {
            _logger.LogWarning(e, "Steam session stopped answering; logging on again");
            await ResetSessionAsync(session, ct);
        }

        session = await EnsureLoggedOnAsync(ct);
        try
        {
            return await action();
        }
        catch (Exception e) when (IsDeadSession(e, ct))
        {
            await ResetSessionAsync(session, ct);
            throw new SteamDepotUnavailableException("Steam session stopped answering again right after logging on.", e);
        }
    }

    private static bool IsDeadSession(Exception e, CancellationToken ct) =>
        e is AsyncJobFailedException || (e is OperationCanceledException && !ct.IsCancellationRequested);

    private async Task ResetSessionAsync(int session, CancellationToken ct)
    {
        await _logonLock.WaitAsync(ct);
        try
        {
            // Another caller already logged on anew; that session is not the one seen failing.
            if (session != _session) return;

            _loggedOn = false;
            _servers = null;
            DisconnectQuietly();
        }
        finally
        {
            _logonLock.Release();
        }
    }

    private async Task<byte[]> GetDepotKeyAsync(uint depotId, uint appId)
    {
        if (_depotKeys.TryGetValue(depotId, out var cached))
            return cached;

        var result = await _steamApps.GetDepotDecryptionKey(depotId, appId);
        if (result.Result != EResult.OK)
            throw new InvalidOperationException($"Failed to get depot key for depot {depotId} (app {appId}): {result.Result}. The depot account likely lacks a license.");

        return _depotKeys.GetOrAdd(depotId, result.DepotKey);
    }

    private async Task<IReadOnlyCollection<CDNServer>> GetServersAsync(CancellationToken ct)
    {
        return _servers ??= await ContentServerDirectoryService.LoadAsync(_steamClient.Configuration, _cellId, ct);
    }

    private async Task<int> EnsureLoggedOnAsync(CancellationToken ct)
    {
        if (IsSessionUp) return Volatile.Read(ref _session);

        await _logonLock.WaitAsync(ct);
        try
        {
            if (IsSessionUp) return _session;

            if (_authFailure is not null && DateTimeOffset.UtcNow < _authFailureUntil)
                throw new SteamDepotUnavailableException("Steam logon recently failed; not retrying yet.", _authFailure);
            _authFailure = null;

            LoadPersistedRefreshToken();
            StartCallbackPump();

            _loggedOn = false;
            DisconnectQuietly();
            // Callbacks queued ahead of this marker belong to an earlier connection and cannot settle this attempt.
            var logonTcs = new TaskCompletionSource<EResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _steamClient.PostCallback(new LogonAttemptCallback(logonTcs));
            _steamClient.Connect();

            try
            {
                var completed = await Task.WhenAny(logonTcs.Task, Task.Delay(LogonTimeout, ct));
                if (completed != logonTcs.Task)
                {
                    logonTcs.TrySetCanceled();
                    _loggedOn = false;
                    DisconnectQuietly();
                    ct.ThrowIfCancellationRequested();
                    throw new SteamDepotUnavailableException("Timed out logging on to Steam.");
                }

                var logonResult = await logonTcs.Task;
                if (logonResult != EResult.OK)
                    throw new SteamDepotUnavailableException($"Steam logon failed: {logonResult}");
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                _authFailure = e;
                _authFailureUntil = DateTimeOffset.UtcNow + AuthFailureCooldown;
                throw e as SteamDepotUnavailableException ?? new SteamDepotUnavailableException("Steam logon failed.", e);
            }

            return Interlocked.Increment(ref _session);
        }
        finally
        {
            _logonLock.Release();
        }
    }

    private void DisconnectQuietly()
    {
        try
        {
            _steamClient.Disconnect();
        }
        catch (Exception e)
        {
            _logger.LogDebug(e, "Disconnecting from Steam threw");
        }
    }

    private void OnLogonAttempt(LogonAttemptCallback callback) => _logonTcs = callback.Logon;

    private async Task OnConnected(SteamClient.ConnectedCallback callback)
    {
        if (_logonTcs is not { Task.IsCompleted: false } logonTcs) return;

        try
        {
            if (_refreshToken is null)
            {
                _logger.LogInformation("Authenticating to Steam with account credentials");
                var authSession = await _steamClient.Authentication.BeginAuthSessionViaCredentialsAsync(new AuthSessionDetails
                {
                    Username = _options.Username,
                    Password = _options.Password,
                    IsPersistentSession = true,
                    Authenticator = new HeadlessAuthenticator(),
                });
                var pollResponse = await authSession.PollingWaitForResultAsync();
                _refreshToken = pollResponse.RefreshToken;
                PersistRefreshToken();
            }

            _steamUser.LogOn(new SteamUser.LogOnDetails
            {
                Username = _options.Username,
                AccessToken = _refreshToken,
                ShouldRememberPassword = true,
                LoginID = _options.LoginId,
            });
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Steam authentication failed");
            _refreshToken = null;
            logonTcs.TrySetException(e);
            DisconnectQuietly();
        }
    }

    private void OnLoggedOn(SteamUser.LoggedOnCallback callback)
    {
        if (_logonTcs is not { Task.IsCompleted: false } logonTcs) return;

        if (callback.Result == EResult.OK)
        {
            _cellId = callback.CellID;
            _loggedOn = true;
            _logger.LogInformation("Logged on to Steam (cell {CellId})", callback.CellID);
        }
        else
        {
            _logger.LogWarning("Steam logon rejected: {Result} / {ExtendedResult}", callback.Result, callback.ExtendedResult);
            if (callback.Result is EResult.AccessDenied or EResult.InvalidPassword or EResult.Expired)
                _refreshToken = null;
        }
        logonTcs.TrySetResult(callback.Result);
    }

    private void OnDisconnected(SteamClient.DisconnectedCallback callback)
    {
        _loggedOn = false;
        _servers = null;
        if (!callback.UserInitiated)
            _logger.LogWarning("Disconnected from Steam; will reconnect on next use");
        _logonTcs?.TrySetResult(EResult.NoConnection);
    }

    private void StartCallbackPump()
    {
        if (_pumpTask is not null) return;
        _pumpCts = new CancellationTokenSource();
        var token = _pumpCts.Token;
        _pumpTask = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await _callbackManager.RunWaitCallbackAsync(token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception e)
                {
                    // The pump is the only thread running callbacks; it must outlive a failing handler.
                    _logger.LogError(e, "A Steam callback handler failed");
                }
            }
        }, CancellationToken.None);
    }

    private void LoadPersistedRefreshToken()
    {
        if (_refreshToken is not null || string.IsNullOrEmpty(_options.RefreshTokenPath)) return;
        try
        {
            if (File.Exists(_options.RefreshTokenPath))
                _refreshToken = File.ReadAllText(_options.RefreshTokenPath).Trim() is { Length: > 0 } token ? token : null;
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Failed to read the persisted Steam refresh token");
        }
    }

    private void PersistRefreshToken()
    {
        if (_refreshToken is null || string.IsNullOrEmpty(_options.RefreshTokenPath)) return;
        try
        {
            File.WriteAllText(_options.RefreshTokenPath, _refreshToken);
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "Failed to persist the Steam refresh token");
        }
    }

    public void Dispose()
    {
        _pumpCts?.Cancel();
        if (_steamClient.IsConnected)
            DisconnectQuietly();
        _pumpCts?.Dispose();
        _logonLock.Dispose();
    }

    private sealed class LogonAttemptCallback(TaskCompletionSource<EResult> logon) : CallbackMsg
    {
        public TaskCompletionSource<EResult> Logon { get; } = logon;
    }

    private sealed class HeadlessAuthenticator : IAuthenticator
    {
        private static InvalidOperationException Error() =>
            new("Steam Guard is enabled on the depot account, but the server runs headless — disable Steam Guard or provide guard data.");

        public Task<string> GetDeviceCodeAsync(bool previousCodeWasIncorrect) => Task.FromException<string>(Error());
        public Task<string> GetEmailCodeAsync(string email, bool previousCodeWasIncorrect) => Task.FromException<string>(Error());
        public Task<bool> AcceptDeviceConfirmationAsync() => Task.FromResult(false);
    }
}