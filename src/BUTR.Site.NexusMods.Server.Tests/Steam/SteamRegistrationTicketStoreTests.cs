using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;

namespace BUTR.Site.NexusMods.Server.Tests.Steam;

/// <summary>
/// The ticket stands in for a Steam assertion whose nonce sign-in already spent, so it must carry the verified
/// identity and work exactly once.
/// </summary>
public sealed class SteamRegistrationTicketStoreTests : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly SteamRegistrationTicketStore _store;

    private static readonly SteamUserId SteamId = SteamUserId.From("76561198000000000");

    public SteamRegistrationTicketStoreTests()
    {
        _store = new SteamRegistrationTicketStore(_cache);
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public void Consume_ReturnsTheIssuedIdentity()
    {
        var queries = new Dictionary<string, string> { ["openid.claimed_id"] = "https://steamcommunity.com/openid/id/76561198000000000" };
        var ticket = _store.Issue(SteamId, queries);

        var consumed = _store.Consume(ticket);

        Assert.NotNull(consumed);
        Assert.Equal(SteamId, consumed.SteamUserId);
        Assert.Equal(queries, consumed.Queries);
    }

    [Fact]
    public void Consume_WorksOnce()
    {
        var ticket = _store.Issue(SteamId, new Dictionary<string, string>());

        Assert.NotNull(_store.Consume(ticket));
        Assert.Null(_store.Consume(ticket));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-issued")]
    public void Consume_RejectsUnknownTickets(string? ticket)
    {
        Assert.Null(_store.Consume(ticket));
    }

    [Fact]
    public void Issue_ReturnsDistinctTickets()
    {
        Assert.NotEqual(_store.Issue(SteamId, new Dictionary<string, string>()), _store.Issue(SteamId, new Dictionary<string, string>()));
    }
}
