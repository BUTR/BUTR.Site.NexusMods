using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.AspNetCore.DataProtection;

namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

/// <summary>
/// A refresh re-mints the token with fresh claims; it must not extend the session or give it a new identity.
/// </summary>
public sealed class TokenGeneratorTests
{
    private readonly IDataProtectionProvider _provider = new EphemeralDataProtectionProvider();

    private static AppUserInfo User(string name) => new()
    {
        UserId = AppUserId.From(Guid.Parse("11111111-1111-1111-1111-111111111111")),
        Name = name,
        AvatarUrl = null,
        ProviderType = AuthenticationProviderType.NexusMods,
        Metadata = new Dictionary<string, string>(),
    };

    private DateTimeOffset ExpiryOf(string token)
    {
        _provider.CreateProtector("BUTR.NexusMods.AuthToken.v1").ToTimeLimitedDataProtector().Unprotect(token, out var expiration);
        return expiration;
    }

    [Fact]
    public async Task Regenerate_KeepsTheOriginalExpiryAndUid()
    {
        var generator = new TokenGenerator(_provider);
        var original = await generator.GenerateTokenAsync(User("before"));
        var originalExpiry = ExpiryOf(original.Token);

        await Task.Delay(1100);
        var remint = await generator.RegenerateTokenAsync(User("after"), original.TokenUid, originalExpiry);

        Assert.Equal(original.TokenUid, remint.TokenUid);
        Assert.Equal(originalExpiry, ExpiryOf(remint.Token));
        Assert.NotEqual(original.Token, remint.Token);
    }

    [Fact]
    public async Task Generate_IssuesANewUidEachTime()
    {
        var generator = new TokenGenerator(_provider);

        var first = await generator.GenerateTokenAsync(User("a"));
        var second = await generator.GenerateTokenAsync(User("a"));

        Assert.NotEqual(first.TokenUid, second.TokenUid);
    }
}
