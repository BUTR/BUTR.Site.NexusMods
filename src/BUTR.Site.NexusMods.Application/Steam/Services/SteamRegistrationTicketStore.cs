using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;

using System;
using System.Buffers.Text;
using System.Security.Cryptography;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

/// <summary>
/// In memory, like <see cref="AppUser.Services.AccountMergeTicketStore"/>: a ticket only has to outlive the
/// registration form, and a restart costs the user one more Steam sign-in.
/// </summary>
[SingletonService<ISteamRegistrationTicketStore>]
internal sealed class SteamRegistrationTicketStore(IMemoryCache cache) : ISteamRegistrationTicketStore
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(15);

    private static string Key(string ticket) => $"SteamRegistrationTicket:{ticket}";

    public string Issue(SteamUserId steamUserId, Dictionary<string, string> queries)
    {
        // A bearer credential for a verified Steam identity: 256 bits from a CSPRNG.
        var ticket = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        cache.Set(Key(ticket), new SteamRegistrationTicket(steamUserId, new Dictionary<string, string>(queries)), Ttl);
        return ticket;
    }

    public SteamRegistrationTicket? Consume(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
            return null;

        var key = Key(ticket);
        if (!cache.TryGetValue(key, out SteamRegistrationTicket? value))
            return null;

        cache.Remove(key);
        return value;
    }
}
