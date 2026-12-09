using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;

namespace BUTR.Site.NexusMods.Server.Tests.AppUser;

/// <summary>
/// A merge ticket authorizes deleting one account into another and stands in for a second trip through the identity
/// provider, so it must be single-use, bound to the session it was issued to, and expire.
/// </summary>
public sealed class AccountMergeTicketStoreTests : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly AccountMergeTicketStore _store;

    private static readonly AppUserId Caller = AppUserId.From(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly AppUserId Source = AppUserId.From(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly AppUserId Stranger = AppUserId.From(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    private static readonly IntegrationUserId SteamIdentity = IntegrationUserId.From("76561198000000000");

    public AccountMergeTicketStoreTests()
    {
        _store = new AccountMergeTicketStore(_cache);
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public void Consume_ReturnsWhatWasIssued()
    {
        var ticket = _store.Issue(Caller, Source, IntegrationType.Steam, SteamIdentity);

        var consumed = _store.Consume(ticket, Caller);

        Assert.NotNull(consumed);
        Assert.Equal(Caller, consumed.TargetUserId);
        Assert.Equal(Source, consumed.SourceUserId);
        Assert.Equal(IntegrationType.Steam, consumed.IntegrationType);
        // Carried so redemption can verify the identity is still on that account.
        Assert.Equal(SteamIdentity, consumed.IntegrationUserId);
    }

    // A ticket is spent on first use; a replayed confirmation must not merge again.
    [Fact]
    public void Consume_IsSingleUse()
    {
        var ticket = _store.Issue(Caller, Source, IntegrationType.Steam, SteamIdentity);

        Assert.NotNull(_store.Consume(ticket, Caller));
        Assert.Null(_store.Consume(ticket, Caller));
    }

    // The ticket is bound to the session that proved control of the identity; a leaked ticket must not let another
    // account pull the source account into itself.
    [Fact]
    public void Consume_RejectsAnotherAccount()
    {
        var ticket = _store.Issue(Caller, Source, IntegrationType.Steam, SteamIdentity);

        Assert.Null(_store.Consume(ticket, Stranger));
    }

    // A failed attempt spends the ticket, so a wrong guess cannot be followed by a right one.
    [Fact]
    public void Consume_ByAnotherAccount_SpendsTheTicket()
    {
        var ticket = _store.Issue(Caller, Source, IntegrationType.Steam, SteamIdentity);

        Assert.Null(_store.Consume(ticket, Stranger));
        Assert.Null(_store.Consume(ticket, Caller));
    }

    [Fact]
    public void Consume_RejectsUnknownAndEmpty()
    {
        Assert.Null(_store.Consume("not-a-ticket", Caller));
        Assert.Null(_store.Consume("", Caller));
    }

    [Fact]
    public void Issue_ProducesUnguessableDistinctTickets()
    {
        var tickets = Enumerable.Range(0, 32).Select(_ => _store.Issue(Caller, Source, IntegrationType.Steam, SteamIdentity)).ToList();

        Assert.Equal(tickets.Count, tickets.Distinct().Count());
        // 32 random bytes as unpadded base64url.
        Assert.All(tickets, t => Assert.Equal(43, t.Length));
        Assert.All(tickets, t => Assert.DoesNotContain('=', t));
    }

    [Fact]
    public void Consume_RejectsATicketWhoseEntryHasExpired()
    {
        var ticket = _store.Issue(Caller, Source, IntegrationType.Steam, SteamIdentity);

        // Stands in for the TTL elapsing: the store keeps no state of its own; an evicted entry is an expired ticket.
        _cache.Clear();

        Assert.Null(_store.Consume(ticket, Caller));
    }
}