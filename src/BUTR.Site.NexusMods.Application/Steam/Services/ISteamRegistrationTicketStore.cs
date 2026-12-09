using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

/// <summary>A Steam identity confirmed by sign-in that found no account.</summary>
internal sealed record SteamRegistrationTicket(SteamUserId SteamUserId, Dictionary<string, string> Queries);

/// <summary>
/// Steam burns the OpenID nonce on the first <c>check_authentication</c>, so the sign-in that discovers a new user
/// spends the proof that registration would need. The ticket carries the verified outcome to registration instead.
/// </summary>
internal interface ISteamRegistrationTicketStore
{
    string Issue(SteamUserId steamUserId, Dictionary<string, string> queries);

    /// <summary>The ticket's identity, or null when it is unknown, expired or already used. Spent either way.</summary>
    SteamRegistrationTicket? Consume(string? ticket);
}
