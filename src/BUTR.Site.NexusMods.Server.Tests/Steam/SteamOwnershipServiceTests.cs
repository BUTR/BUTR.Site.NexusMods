using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace BUTR.Site.NexusMods.Server.Tests.Steam;

/// <summary>
/// Steam's check_authentication only proves Steam issued the assertion, not that it was issued for this site or for
/// the account now linking it. These checks run before Steam is asked.
/// </summary>
public sealed class SteamOwnershipServiceTests : IDisposable
{
    private const string RedirectUri = "https://butr.example/steam-openid-callback";
    private const string ClaimedId = "https://steamcommunity.com/openid/id/76561198000000000";

    private static readonly AppUserId Caller = AppUserId.From(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly AppUserId Stranger = AppUserId.From(Guid.Parse("22222222-2222-2222-2222-222222222222"));

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly SteamLinkNonceStore _nonceStore;
    private readonly FakeSteamCommunityClient _steam = new();
    private readonly SteamOwnershipService _service;

    public SteamOwnershipServiceTests()
    {
        _nonceStore = new SteamLinkNonceStore(_cache);
        _service = new SteamOwnershipService(_steam, null!, _nonceStore, new Snapshot(new SteamAPIOptions { RedirectUri = RedirectUri }));
    }

    public void Dispose() => _cache.Dispose();

    private static Dictionary<string, string> Assertion(string returnTo = RedirectUri) => new()
    {
        ["openid.ns"] = "http://specs.openid.net/auth/2.0",
        ["openid.mode"] = "id_res",
        ["openid.op_endpoint"] = "https://steamcommunity.com/openid/login",
        ["openid.claimed_id"] = ClaimedId,
        ["openid.identity"] = ClaimedId,
        ["openid.return_to"] = returnTo,
        ["openid.response_nonce"] = "2026-12-07T00:00:00Zabc",
        ["openid.assoc_handle"] = "1234567890",
        ["openid.signed"] = "signed,op_endpoint,claimed_id,identity,return_to,response_nonce,assoc_handle",
        ["openid.sig"] = "sig",
    };

    [Fact]
    public async Task Login_AcceptsAnAssertionForThisSite()
    {
        var (error, steamUserId) = await _service.ConfirmIdentityAsync(Assertion(), CancellationToken.None);

        Assert.Null(error);
        Assert.Equal(SteamUserId.From("76561198000000000"), steamUserId);
        Assert.Equal(1, _steam.Calls);
    }

    [Theory]
    [InlineData("https://attacker.example/steam-openid-callback")]
    [InlineData("https://butr.example/other-path")]
    [InlineData("http://butr.example/steam-openid-callback")]
    public async Task Login_RejectsAnAssertionMadeForAnotherReturnTo(string returnTo)
    {
        var (error, _) = await _service.ConfirmIdentityAsync(Assertion(returnTo), CancellationToken.None);

        Assert.NotNull(error);
        Assert.Equal(0, _steam.Calls);
    }

    [Theory]
    [InlineData("openid.op_endpoint", "https://evil.example/openid/login")]
    [InlineData("openid.identity", "https://steamcommunity.com/openid/id/76561198000000001")]
    [InlineData("openid.claimed_id", "https://evil.steamcommunity.com/openid/id/76561198000000000")]
    [InlineData("openid.mode", "cancel")]
    [InlineData("openid.signed", "signed,op_endpoint,claimed_id,identity,response_nonce,assoc_handle")]
    public async Task Login_RejectsMalformedAssertions(string key, string value)
    {
        var assertion = Assertion();
        assertion[key] = value;

        var (error, _) = await _service.ConfirmIdentityAsync(assertion, CancellationToken.None);

        Assert.NotNull(error);
        Assert.Equal(0, _steam.Calls);
    }

    [Fact]
    public async Task Link_AcceptsTheNonceIssuedToTheCaller()
    {
        var nonce = _nonceStore.Issue(Caller);

        var (error, _) = await _service.ConfirmLinkIdentityAsync(Assertion($"{RedirectUri}?link={nonce}"), Caller, CancellationToken.None);

        Assert.Null(error);
    }

    // The CSRF case: an attacker's own callback URL, replayed in a signed-in victim's browser.
    [Fact]
    public async Task Link_RejectsANonceIssuedToAnotherAccount()
    {
        var nonce = _nonceStore.Issue(Stranger);

        var (error, _) = await _service.ConfirmLinkIdentityAsync(Assertion($"{RedirectUri}?link={nonce}"), Caller, CancellationToken.None);

        Assert.NotNull(error);
        Assert.Equal(0, _steam.Calls);
    }

    [Fact]
    public async Task Link_RejectsAnAssertionWithoutANonce()
    {
        var (error, _) = await _service.ConfirmLinkIdentityAsync(Assertion(), Caller, CancellationToken.None);

        Assert.NotNull(error);
    }

    [Fact]
    public async Task Link_NonceIsSingleUse()
    {
        var nonce = _nonceStore.Issue(Caller);
        var assertion = Assertion($"{RedirectUri}?link={nonce}");

        await _service.ConfirmLinkIdentityAsync(assertion, Caller, CancellationToken.None);
        var (error, _) = await _service.ConfirmLinkIdentityAsync(assertion, Caller, CancellationToken.None);

        Assert.NotNull(error);
    }

    // Only the signed openid.return_to counts: a loose query parameter of the same name is ignored.
    [Fact]
    public async Task Link_IgnoresANonceOutsideTheSignedReturnTo()
    {
        var nonce = _nonceStore.Issue(Caller);
        var assertion = Assertion();
        assertion["link"] = nonce;

        var (error, _) = await _service.ConfirmLinkIdentityAsync(assertion, Caller, CancellationToken.None);

        Assert.NotNull(error);
    }

    private sealed class FakeSteamCommunityClient : ISteamCommunityClient
    {
        public int Calls { get; private set; }

        public Task<bool> ConfirmIdentityAsync(Dictionary<string, string> parameters, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(true);
        }
    }

    private sealed class Snapshot : IOptionsSnapshot<SteamAPIOptions>
    {
        public Snapshot(SteamAPIOptions value) => Value = value;

        public SteamAPIOptions Value { get; }

        public SteamAPIOptions Get(string? name) => Value;
    }
}
