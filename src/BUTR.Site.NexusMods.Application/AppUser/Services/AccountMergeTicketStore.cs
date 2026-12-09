using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;

using System;
using System.Buffers.Text;
using System.Security.Cryptography;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

/// <summary>
/// In-memory store, like the OAuth state and PKCE verifiers (see GetNexusModsOAuthUrlQueryHandler): a ticket
/// only has to outlive one confirmation click, and a restart costs the user a repeat of the link attempt.
/// Running more than one instance requires moving these, and the OAuth state, to a distributed cache.
/// </summary>
[SingletonService<IAccountMergeTicketStore>]
internal sealed class AccountMergeTicketStore(IMemoryCache cache) : IAccountMergeTicketStore
{
    /// Long enough to read what the merge brings along and decide; short enough that a ticket left in a
    /// closed tab is not redeemable much later.
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    private static string Key(string ticket) => $"AccountMergeTicket:{ticket}";

    public string Issue(AppUserId targetUserId, AppUserId sourceUserId, IntegrationType integrationType, IntegrationUserId integrationUserId)
    {
        // 256 bits from a CSPRNG: the ticket is a bearer credential for a destructive, irreversible
        // operation, so it must not be guessable within its lifetime.
        var ticket = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        cache.Set(Key(ticket), new AccountMergeTicket(targetUserId, sourceUserId, integrationType, integrationUserId), Ttl);
        return ticket;
    }

    public AccountMergeTicket? Consume(string ticket, AppUserId callerUserId)
    {
        if (string.IsNullOrEmpty(ticket))
            return null;

        var key = Key(ticket);
        if (!cache.TryGetValue(key, out AccountMergeTicket? value) || value is null)
            return null;

        // Removed before the caller is checked, so a ticket probed by the wrong account is spent rather
        // than left available for another guess.
        cache.Remove(key);

        return value.TargetUserId == callerUserId ? value : null;
    }
}