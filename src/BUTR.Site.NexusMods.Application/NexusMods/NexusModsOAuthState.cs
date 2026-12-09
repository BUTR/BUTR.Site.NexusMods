using Microsoft.Extensions.Caching.Memory;

namespace BUTR.Site.NexusMods.Application.NexusMods;

/// <summary>
/// PKCE verifiers of Nexus Mods sign-ins in progress, keyed by OAuth <c>state</c>. The verifier never leaves the
/// server, so a stolen authorization code cannot be redeemed without the state the flow started with.
/// </summary>
internal static class NexusModsOAuthState
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private static string Key(Guid state) => $"NMOAUTH-{state}";

    public static void Store(IMemoryCache cache, Guid state, string codeVerifier) => cache.Set(Key(state), codeVerifier, Ttl);

    // Single use: the entry is removed whether or not the code exchange that follows succeeds.
    public static string? Take(IMemoryCache cache, Guid state)
    {
        if (!cache.TryGetValue(Key(state), out string? codeVerifier))
            return null;
        cache.Remove(Key(state));
        return codeVerifier;
    }
}
