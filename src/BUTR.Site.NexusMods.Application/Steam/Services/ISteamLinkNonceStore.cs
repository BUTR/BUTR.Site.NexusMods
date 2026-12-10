using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

internal interface ISteamLinkNonceStore
{
    string Issue(AppUserId userId);

    /// <summary>
    /// True when <paramref name="nonce"/> was issued to <paramref name="callerUserId"/> and not yet used. A nonce is spent either way.
    /// </summary>
    bool Consume(string? nonce, AppUserId callerUserId);
}
