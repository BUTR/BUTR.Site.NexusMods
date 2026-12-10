using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Memory;

using System;
using System.Buffers.Text;
using System.Security.Cryptography;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

/// <summary>
/// Binds a Steam link round trip to the account that started it. Steam OpenID has no <c>state</c>, so the nonce
/// travels inside <c>openid.return_to</c>, which Steam signs. In memory, like <see cref="AppUser.Services.AccountMergeTicketStore"/>.
/// </summary>
[SingletonService<ISteamLinkNonceStore>]
internal sealed class SteamLinkNonceStore(IMemoryCache cache) : ISteamLinkNonceStore
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private static string Key(string nonce) => $"SteamLinkNonce:{nonce}";

    public string Issue(AppUserId userId)
    {
        var nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        cache.Set(Key(nonce), userId, Ttl);
        return nonce;
    }

    public bool Consume(string? nonce, AppUserId callerUserId)
    {
        if (string.IsNullOrEmpty(nonce))
            return false;

        var key = Key(nonce);
        if (!cache.TryGetValue(key, out AppUserId issuedTo))
            return false;

        // Spent before the caller is compared, so a nonce replayed by another account cannot be retried.
        cache.Remove(key);
        return issuedTo == callerUserId;
    }
}
