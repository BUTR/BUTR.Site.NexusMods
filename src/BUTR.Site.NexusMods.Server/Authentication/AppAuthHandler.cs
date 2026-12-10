using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Extensions;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

using NodaTime.Extensions;

using System;
using System.Linq;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Authentication;

/// <summary>
/// Validates the session token, then checks it against the account's current <see cref="AppUserEntity.TokenGeneration"/>,
/// <see cref="AppUserEntity.MetadataVersion"/> and signed-out tokens (one cached read). A stale metadata version is
/// answered with claims rebuilt from the database and an <c>Authentication-Refresh</c> header carrying the re-minted
/// token. This runs here rather than in a middleware because authorization re-authenticates every scheme listed on
/// the endpoint and replaces <c>HttpContext.User</c> with the handler's result.
/// </summary>
public sealed class AppAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IDataProtectionProvider dataProtectionProvider,
    IHostEnvironment environment,
    IUserInfoProvider userInfoProvider,
    ITokenGenerator tokenGenerator,
    IUserTokenStateCache tokenStateCache,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string RefreshHeaderName = "Authentication-Refresh";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var ct = Context.RequestAborted;

        var token = string.Empty;

        if (Request.Headers.TryGetValue(HeaderNames.Authorization, out var auth))
        {
            if (AuthenticationHeaderValue.TryParse(auth.ToString(), out var header))
            {
                if (header.Scheme.Equals(Scheme.Name, StringComparison.OrdinalIgnoreCase))
                {
                    token = header.Parameter;
                }
                else return AuthenticateResult.NoResult(); // Other provider will handle
            }
            else return AuthenticateResult.NoResult(); // Other provider will handle
        }

        if (string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.Fail("Token Not Found!");
        }

        var protector = dataProtectionProvider
            .CreateProtector("BUTR.NexusMods.AuthToken.v1")
            .ToTimeLimitedDataProtector();

        string decryptedToken;
        DateTimeOffset expiresAt;
        try
        {
            decryptedToken = protector.Unprotect(token, out expiresAt);
        }
        catch (Exception ex) // CryptographicException / SecurityTokenExpired equivalent
        {
            return AuthenticateResult.Fail(environment.IsDevelopment() ? ex : new Exception("Token invalid or expired."));
        }

        AppTokenData? model;
        try
        {
            model = JsonSerializer.Deserialize<AppTokenData?>(decryptedToken, SerializerContext.Default.AppTokenData);
        }
        catch (Exception ex)
        {
            if (environment.IsDevelopment())
            {
                return AuthenticateResult.Fail(ex);
            }

            return AuthenticateResult.Fail("Failed to parse token!");
        }

        if (model is null)
        {
            return AuthenticateResult.Fail("Token is empty!");
        }

        var state = await GetTokenStateAsync(model.UserId, ct);
        if (state is null)
            return AuthenticateResult.Fail("Account no longer exists.");

        if (model.Metadata.GetTokenGeneration() < state.TokenGeneration || state.RevokedTokenUids.Contains(model.TokenUid))
            return AuthenticateResult.Fail("Token is revoked.");

        if (model.Metadata.GetMetadataVersion() == state.MetadataVersion)
            return Success(AppClaimsFactory.Build(model.UserId, model.Name, model.AvatarUrl, model.ProviderType, model.Metadata, model.TokenUid));

        // Never fall back to the token's claims here: they are exactly what changed (for example a revoked role).
        var metadataResult = await userInfoProvider.GetUserInfo(model.UserId, ct);
        if (metadataResult.IsFailure || metadataResult.Value is not { } metadata)
            return AuthenticateResult.Fail("Failed to refresh the token.");

        var generated = await tokenGenerator.RegenerateTokenAsync(new AppUserInfo
        {
            UserId = model.UserId,
            Name = model.Name,
            AvatarUrl = model.AvatarUrl,
            ProviderType = model.ProviderType ?? AuthenticationProviderType.None,
            Metadata = metadata,
        }, model.TokenUid, expiresAt);

        Response.Headers[RefreshHeaderName] = $"Bearer {generated.Token}";
        Response.Headers.Append(HeaderNames.AccessControlExposeHeaders, RefreshHeaderName);

        return Success(AppClaimsFactory.Build(model.UserId, model.Name, model.AvatarUrl, model.ProviderType, metadata, generated.TokenUid));
    }

    private AuthenticateResult Success(System.Security.Claims.ClaimsPrincipal principal)
    {
        var props = new AuthenticationProperties
        {
            IsPersistent = false,
            AllowRefresh = false,
        };
        return AuthenticateResult.Success(new AuthenticationTicket(principal, props, Scheme.Name));
    }

    private async Task<UserTokenState?> GetTokenStateAsync(AppUserId userId, CancellationToken ct)
    {
        if (tokenStateCache.TryGet(userId, out var cached))
            return cached;

        var now = timeProvider.GetCurrentInstant();
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);
        var dbState = await unitOfRead.Query<AppUserEntity>()
            .Where(x => x.Id == userId)
            .Select(x => new
            {
                x.MetadataVersion,
                x.TokenGeneration,
                RevokedTokenUids = x.RevokedTokens.Where(t => t.ExpiresAt > now).Select(t => t.TokenUid).ToList(),
            })
            .FirstOrDefaultAsync(ct);

        // No row: the account is deleted or merged away.
        if (dbState is null)
            return null;

        var state = new UserTokenState(dbState.MetadataVersion, dbState.TokenGeneration, dbState.RevokedTokenUids.ToHashSet());
        tokenStateCache.Set(userId, state);
        return state;
    }
}
