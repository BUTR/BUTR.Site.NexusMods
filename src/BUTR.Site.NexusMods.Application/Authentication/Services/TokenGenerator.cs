using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Helpers;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.Authentication.Services;

[ScopedService<ITokenGenerator>]
internal sealed class TokenGenerator(
    IDataProtectionProvider dataProtectionProvider) : ITokenGenerator
{
    public Task<GeneratedToken> GenerateTokenAsync(AppUserInfo userInfo) =>
        Task.FromResult(Generate(userInfo, Guid.NewGuid(), DateTimeOffset.UtcNow + AppTokenDefaults.Lifetime));

    public Task<GeneratedToken> RegenerateTokenAsync(AppUserInfo userInfo, Guid tokenUid, DateTimeOffset expiresAt) =>
        Task.FromResult(Generate(userInfo, tokenUid, expiresAt));

    private GeneratedToken Generate(AppUserInfo userInfo, Guid tokenUid, DateTimeOffset expiresAt)
    {
        var protector = dataProtectionProvider
            .CreateProtector("BUTR.NexusMods.AuthToken.v1")
            .ToTimeLimitedDataProtector();

        var model = new AppTokenData
        {
            UserId = userInfo.UserId,
            Name = UsernameRules.Truncate(userInfo.Name),
            AvatarUrl = userInfo.AvatarUrl,
            ProviderType = userInfo.ProviderType,
            Metadata = userInfo.Metadata,

            TokenUid = tokenUid,
        };

        var rawToken = JsonSerializer.Serialize(model, SerializerContext.Default.AppTokenData);
        var token = protector.Protect(rawToken, expiresAt);

        return new GeneratedToken(token, model.TokenUid);
    }
}