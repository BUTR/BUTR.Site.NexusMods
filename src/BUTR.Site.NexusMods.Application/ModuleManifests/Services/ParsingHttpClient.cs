using BUTR.Site.NexusMods.Parsing.Contracts;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.ModuleManifests.Services;

/// <summary>
/// Calls the parsing service. An unreachable or overloaded service surfaces as <see cref="ParsingUnavailableException"/>;
/// a request the service took but never answered (it died on the file, or the client timeout ran out) as
/// <see cref="ParsingInterruptedException"/>; a rejected request or an unreadable answer as a plain failure. The last
/// two are the file's failure.
/// <para>
/// A dropped connection is retried once, one retry at a time in the whole process, after the service answers its
/// liveness check again: when the service dies on one file, every request in flight drops with it, and only the file
/// that drops again alone is charged. A service that does not come back stops the run instead.
/// </para>
/// <para>
/// Every request, retries included, first takes a slot of <see cref="ParsingGate"/>. The wait happens before
/// <see cref="HttpClient.Timeout"/> starts, so time queued here is never charged to the file.
/// </para>
/// <para>
/// Crash report diagnostics serve a web request, so they never wait: no free slot, no connection, a 5xx, a dropped
/// connection or their short timeout ends the call at once, without the liveness wait or a retry.
/// </para>
/// </summary>
internal sealed class ParsingHttpClient : IParsingClient
{
    // Thousands of manifests with their full JSON still fit; past this the answer is not trusted to be one.
    public const int MaxResponseSize = 64 * 1024 * 1024;

    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(12);
    public static readonly TimeSpan DefaultCrashReportTimeout = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan DefaultDiagnosticsTimeout = TimeSpan.FromSeconds(30);

    // Long enough for a container restart after an out-of-memory kill.
    public static readonly TimeSpan DefaultRecoveryWait = TimeSpan.FromMinutes(2);

    private static readonly MediaTypeHeaderValue PlainText = new("text/plain") { CharSet = "utf-8" };

    private readonly HttpClient _httpClient;
    private readonly ParsingGate _gate;
    private readonly TimeSpan _crashReportTimeout;
    private readonly TimeSpan _diagnosticsTimeout;
    private readonly TimeSpan _recoveryWait;
    private readonly TimeSpan _recoveryPollInterval;

    public ParsingHttpClient(HttpClient httpClient, ParsingGate gate, TimeSpan? crashReportTimeout = null, TimeSpan? diagnosticsTimeout = null)
        : this(httpClient, gate, DefaultRecoveryWait, TimeSpan.FromSeconds(2), crashReportTimeout, diagnosticsTimeout) { }

    internal ParsingHttpClient(HttpClient httpClient, ParsingGate gate, TimeSpan recoveryWait, TimeSpan recoveryPollInterval,
        TimeSpan? crashReportTimeout = null, TimeSpan? diagnosticsTimeout = null)
    {
        _httpClient = httpClient;
        _gate = gate;
        _recoveryWait = recoveryWait;
        _recoveryPollInterval = recoveryPollInterval;
        _crashReportTimeout = crashReportTimeout ?? DefaultCrashReportTimeout;
        _diagnosticsTimeout = diagnosticsTimeout ?? DefaultDiagnosticsTimeout;
    }

    public Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct) =>
        PostAsync(() => JsonRequest("parse/nexusmods", request, ParsingJsonContext.Default.NexusModsParseRequest), _gate.Requests, null, ParsingJsonContext.Default.ModParseResponse, ct);

    public Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct) =>
        PostAsync(() => JsonRequest("parse/steam-workshop", request, ParsingJsonContext.Default.SteamWorkshopParseRequest), _gate.Requests, null, ParsingJsonContext.Default.ModParseResponse, ct);

    /// <summary>The report goes as the raw UTF-8 body: as JSON, every quote and angle bracket of it would be escaped.</summary>
    public Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct)
    {
        // Sent as downloaded or posted: the service applies the same UTF-8 and NUL clean-up as the in-process reader.
        HttpRequestMessage Request() => new(HttpMethod.Post, $"parse/crash-report?version={version.ToString(CultureInfo.InvariantCulture)}")
        {
            Content = new ReadOnlyMemoryContent(content) { Headers = { ContentType = PlainText } },
        };

        return origin == CrashReportParseOrigin.Diagnostics
            ? PostNowAsync(Request, _gate.Diagnostics, _diagnosticsTimeout, ParsingJsonContext.Default.CrashReportParseResponse, ct)
            : PostAsync(Request, _gate.CrashReports, _crashReportTimeout, ParsingJsonContext.Default.CrashReportParseResponse, ct);
    }

    private static HttpRequestMessage JsonRequest<TRequest>(string path, TRequest request, JsonTypeInfo<TRequest> requestType) =>
        new(HttpMethod.Post, path) { Content = JsonContent.Create(request, requestType) };

    private async Task<TResponse> PostAsync<TResponse>(Func<HttpRequestMessage> request, SemaphoreSlim slots, TimeSpan? timeout, JsonTypeInfo<TResponse> responseType, CancellationToken ct)
    {
        try
        {
            return await PostOnceAsync(request, slots, timeout, responseType, ct);
        }
        // A client timeout already cost the full wait: counted, not retried.
        catch (ParsingInterruptedException e) when (e.InnerException is not OperationCanceledException)
        {
            await _gate.Retries.WaitAsync(ct);
            try
            {
                await WaitUntilLiveAsync(e, ct);
                return await PostOnceAsync(request, slots, timeout, responseType, ct);
            }
            finally
            {
                _gate.Retries.Release();
            }
        }
    }

    private async Task<TResponse> PostNowAsync<TResponse>(Func<HttpRequestMessage> request, SemaphoreSlim slots, TimeSpan timeout, JsonTypeInfo<TResponse> responseType, CancellationToken ct)
    {
        if (!await slots.WaitAsync(0, ct))
            throw new ParsingUnavailableException("Every slot for crash report diagnostics is in use.");
        try
        {
            return await SendAndReadAsync(request, timeout, responseType, ct);
        }
        finally
        {
            slots.Release();
        }
    }

    private async Task WaitUntilLiveAsync(ParsingInterruptedException interruption, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow + _recoveryWait;
        while (true)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
                throw new ParsingUnavailableException($"The parsing service did not come back within {_recoveryWait} after a request broke off.", interruption);

            using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            attemptCts.CancelAfter(remaining);
            try
            {
                using var response = await _httpClient.GetAsync("health/live", attemptCts.Token);
                if (response.IsSuccessStatusCode)
                    return;
            }
            catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or OperationCanceledException) { }

            await Task.Delay(_recoveryPollInterval, ct);
        }
    }

    private async Task<TResponse> PostOnceAsync<TResponse>(Func<HttpRequestMessage> request, SemaphoreSlim slots, TimeSpan? timeout, JsonTypeInfo<TResponse> responseType, CancellationToken ct)
    {
        await slots.WaitAsync(ct);
        try
        {
            return await SendAndReadAsync(request, timeout, responseType, ct);
        }
        finally
        {
            slots.Release();
        }
    }

    // The per-call timeout, when there is one, runs on top of HttpClient.Timeout and also covers reading the body.
    private async Task<TResponse> SendAndReadAsync<TResponse>(Func<HttpRequestMessage> createRequest, TimeSpan? timeout, JsonTypeInfo<TResponse> responseType, CancellationToken ct)
    {
        using var timeoutCts = timeout is null ? null : CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (timeout is { } limit)
            timeoutCts!.CancelAfter(limit);
        var callCt = timeoutCts?.Token ?? ct;

        using var httpRequest = createRequest();
        HttpResponseMessage? response = null;
        ReadOnlyMemory<byte> body;
        try
        {
            response = await SendAsync(httpRequest, callCt, ct);
            body = await ReadBodyAsync(response.Content, callCt, ct);
        }
        catch (OperationCanceledException e) when (ct.IsCancellationRequested && e.CancellationToken != ct)
        {
            response?.Dispose();
            throw new OperationCanceledException(e.Message, e, ct);
        }
        catch
        {
            response?.Dispose();
            throw;
        }
        using var _ = response;

        if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int) response.StatusCode >= 500)
            throw new ParsingUnavailableException($"The parsing service answered {(int) response.StatusCode} {response.StatusCode}.");
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"The parsing service rejected the request: {(int) response.StatusCode} {response.StatusCode} {Clip(Encoding.UTF8.GetString(body.Span), 1024)}");

        try
        {
            return JsonSerializer.Deserialize(body.Span, responseType)
                   ?? throw new InvalidDataException("The parsing service answered with an empty body.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("The parsing service answered with an unreadable body.", e);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken timeoutCt, CancellationToken ct)
    {
        try
        {
            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCt);
        }
        catch (HttpRequestException e) when (e.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError
                                                 or HttpRequestError.SecureConnectionError or HttpRequestError.ProxyTunnelError)
        {
            throw new ParsingUnavailableException("The parsing service could not be reached.", e);
        }
        catch (HttpRequestException e)
        {
            throw new ParsingInterruptedException("The parsing service took the request but its answer broke off.", e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new ParsingInterruptedException("The parsing service did not answer within the client timeout.", e);
        }
    }

    private static async Task<ReadOnlyMemory<byte>> ReadBodyAsync(HttpContent content, CancellationToken timeoutCt, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseSize)
            throw new InvalidDataException($"The parsing service's answer is over the {MaxResponseSize} byte limit.");

        // Sized up front when the length is known, so a large answer is not copied while the buffer grows.
        using var buffer = new MemoryStream((int) (content.Headers.ContentLength ?? 0));
        try
        {
            await using var stream = await content.ReadAsStreamAsync(timeoutCt);
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, timeoutCt)) > 0)
            {
                if (buffer.Length + read > MaxResponseSize)
                    throw new InvalidDataException($"The parsing service's answer is over the {MaxResponseSize} byte limit.");
                buffer.Write(chunk, 0, read);
            }
        }
        catch (Exception e) when (e is IOException or HttpRequestException)
        {
            throw new ParsingInterruptedException("The parsing service's answer broke off.", e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new ParsingInterruptedException("The parsing service did not answer within the client timeout.", e);
        }
        return buffer.GetBuffer().AsMemory(0, (int) buffer.Length);
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];
}
