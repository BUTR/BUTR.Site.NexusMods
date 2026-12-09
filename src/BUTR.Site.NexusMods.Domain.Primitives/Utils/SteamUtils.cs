using System;
using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Shared.Helpers;

public static class SteamUtils
{
    private static bool TryGetSteamCommunityUri(string? url, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;

        if (url is null)
            return false;

        if (!Uri.TryCreate(url, UriKind.Absolute, out uri) && !Uri.TryCreate($"https://{url}", UriKind.Absolute, out uri))
            return false;

        return UrlHostUtils.IsHostOrSubdomainOf(uri.Host, "steamcommunity.com");
    }

    public static bool TryParse(string url, [NotNullWhen(true)] out string? steamId)
    {
        steamId = default;

        if (!TryGetSteamCommunityUri(url, out var uri))
            return false;

        // OpenID claimed_id path: /openid/id/{steamId}
        if (uri.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not [_, _, var id])
            return false;

        steamId = id;
        return true;
    }

    public static bool TryParseWorkshopId(string url, [NotNullWhen(true)] out string? steamId)
    {
        steamId = default;

        if (!TryGetSteamCommunityUri(url, out var uri))
            return false;

        // Workshop item: /sharedfiles/filedetails/?id={steamId}
        var split = uri.PathAndQuery.Split(['/', '?', '='], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (split.Length < 3)
            return false;

        steamId = split[^1];
        return true;
    }
}