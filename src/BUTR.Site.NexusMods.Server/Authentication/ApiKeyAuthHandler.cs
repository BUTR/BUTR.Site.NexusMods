using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Extensions;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

using System;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Authentication;

public sealed class ApiKeyAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IApiKeyAuthenticator _authenticator;
    private readonly IUserInfoProvider _userInfoProvider;

    public ApiKeyAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,

        IApiKeyAuthenticator authenticator,
        IUserInfoProvider userInfoProvider) : base(options, logger, encoder)
    {
        _authenticator = authenticator;
        _userInfoProvider = userInfoProvider;
    }

    public static bool IsPresent(HttpRequest request) => !string.IsNullOrEmpty(ReadKey(request));

    private static string ReadKey(HttpRequest request)
    {
        if (request.Headers.TryGetValue(ApiKeyAuthenticationDefaults.HeaderName, out var apiKeyHeader))
            return apiKeyHeader.ToString();

        if (request.Headers.TryGetValue(HeaderNames.Authorization, out var auth)
            && AuthenticationHeaderValue.TryParse(auth.ToString(), out var header)
            && header.Scheme.Equals(ApiKeyAuthenticationDefaults.AuthenticationScheme, StringComparison.OrdinalIgnoreCase))
            return header.Parameter ?? string.Empty;

        return string.Empty;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var ct = Context.RequestAborted;

        var rawKey = ReadKey(Request);

        if (string.IsNullOrEmpty(rawKey))
            return AuthenticateResult.NoResult(); // Other provider will handle

        var userId = await _authenticator.AuthenticateAsync(rawKey, ct);
        if (userId is not { } uid)
            return AuthenticateResult.Fail("API key invalid or revoked.");

        var metadataResult = await _userInfoProvider.GetUserInfo(uid, ct);
        if (metadataResult.IsFailure || metadataResult.Value is not { } metadata)
            return AuthenticateResult.Fail("API key owner no longer exists.");

        var name = metadata.GetUsername() ?? string.Empty;
        var principal = AppClaimsFactory.Build(uid, name, avatarUrl: null, providerType: null, metadata, tokenUid: Guid.Empty, ApiKeyAuthenticationDefaults.AuthenticationType);
        var props = new AuthenticationProperties { IsPersistent = false, AllowRefresh = false };
        return AuthenticateResult.Success(new AuthenticationTicket(principal, props, Scheme.Name));
    }
}