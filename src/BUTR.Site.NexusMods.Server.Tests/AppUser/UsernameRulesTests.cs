using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.AspNetCore.DataProtection;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

/// <summary>
/// The username travels inside the session token (a request header), so it must stay short and printable; names
/// stored before the rule existed must still allow signing in to rename.
/// </summary>
public sealed class UsernameRulesTests
{
    [Theory]
    [InlineData("Aragas")]
    [InlineData("  padded  ")]
    [InlineData("Ünïcödé 名前")]
    public void GetError_AcceptsOrdinaryNames(string name) => Assert.Null(UsernameRules.GetError(name));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GetError_RejectsEmpty(string name) => Assert.NotNull(UsernameRules.GetError(name));

    [Theory]
    [InlineData(0x0000)] // NUL
    [InlineData(0x0007)] // BEL
    [InlineData(0x000A)] // line feed
    [InlineData(0x202E)] // right-to-left override
    [InlineData(0x2066)] // left-to-right isolate
    [InlineData(0x200F)] // right-to-left mark
    [InlineData(0x200B)] // zero-width space
    [InlineData(0x200D)] // zero-width joiner
    [InlineData(0xFEFF)] // zero-width no-break space
    [InlineData(0x2028)] // line separator
    public void GetError_RejectsControlBidiAndInvisible(int codePoint) => Assert.NotNull(UsernameRules.GetError("ab" + (char) codePoint + "cd"));

    [Fact]
    public void GetError_RejectsLoneSurrogate() => Assert.NotNull(UsernameRules.GetError("lone" + (char) 0xD800 + "surrogate"));

    [Fact]
    public void GetError_EnforcesMaxLengthAfterTrim()
    {
        Assert.Null(UsernameRules.GetError(new string('a', UsernameRules.MaxLength)));
        Assert.Null(UsernameRules.GetError(" " + new string('a', UsernameRules.MaxLength) + " "));
        Assert.NotNull(UsernameRules.GetError(new string('a', UsernameRules.MaxLength + 1)));
        Assert.NotNull(UsernameRules.GetError(new string('a', 23_814)));
    }

    [Fact]
    public void Sanitize_CleansProviderNames()
    {
        Assert.Equal("ab", UsernameRules.Sanitize(" a" + (char) 0x200B + "b" + (char) 0x202E + " "));
        Assert.Null(UsernameRules.Sanitize(new string((char) 0x200B, 2)));
        Assert.Null(UsernameRules.Sanitize(null));
        Assert.Equal(UsernameRules.MaxLength, UsernameRules.Sanitize(new string('x', 500))!.Length);
    }

    [Fact]
    public void Truncate_DoesNotSplitSurrogatePair()
    {
        var name = new string('a', UsernameRules.MaxLength - 1) + "\U0001F600" + "tail";

        var truncated = UsernameRules.Truncate(name);

        Assert.Equal(UsernameRules.MaxLength - 1, truncated.Length);
        Assert.False(char.IsHighSurrogate(truncated[^1]));
    }

    [Fact]
    public void ChangeUsername_RejectsInvalidAndTrimsValid()
    {
        var user = AppUserEntity.Register(Instant.FromUtc(2026, 1, 1, 0, 0), "start");

        Assert.Throws<InvalidInputException>(() => user.ChangeUsername(new string('a', 100)));
        Assert.Throws<InvalidInputException>(() => user.ChangeUsername("bad" + (char) 0x202E + "name"));
        Assert.Equal("start", user.Username);

        user.ChangeUsername("  renamed ");
        Assert.Equal("renamed", user.Username);
    }

    [Fact]
    public void Register_SanitizesTheProviderName()
    {
        var user = AppUserEntity.Register(Instant.FromUtc(2026, 1, 1, 0, 0), "na" + (char) 0x200B + "me" + new string('z', 200));

        Assert.NotNull(user.Username);
        Assert.Null(UsernameRules.GetError(user.Username));
    }

    [Fact]
    public async Task TokenGenerator_TruncatesAnOversizedName()
    {
        var provider = new EphemeralDataProtectionProvider();
        var generator = new TokenGenerator(provider);

        var token = await generator.GenerateTokenAsync(new AppUserInfo
        {
            UserId = AppUserId.From(Guid.NewGuid()),
            Name = new string('n', 30_000),
            AvatarUrl = null,
            ProviderType = AuthenticationProviderType.NexusMods,
            Metadata = new Dictionary<string, string>(),
        });

        Assert.True(token.Token.Length < 2_000, $"token is {token.Token.Length} characters");
    }
}
