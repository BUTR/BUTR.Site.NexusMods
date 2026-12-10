using System;
using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Shared.Helpers;

public static class NexusModsUtils
{
    private static bool TryGetNexusModsPath(string? url, [NotNullWhen(true)] out string[]? segments)
    {
        segments = null;

        if (url is null)
            return false;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) && !Uri.TryCreate($"https://{url}", UriKind.Absolute, out uri))
            return false;

        if (!UrlHostUtils.IsHostOrSubdomainOf(uri.Host, "nexusmods.com"))
            return false;

        segments = uri.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return true;
    }

    public static bool TryParseModUrl(string? url, [NotNullWhen(true)] out string? gameDomain, out uint modId)
    {
        gameDomain = default;
        modId = default;

        if (!TryGetNexusModsPath(url, out var split))
            return false;

        if (split is not [var domain, var mods, var modIdRaw])
            return false;

        if (!string.Equals(mods, "mods", StringComparison.OrdinalIgnoreCase))
            return false;

        if (!uint.TryParse(modIdRaw, out var modIdNumber))
            return false;

        gameDomain = domain.ToLowerInvariant();
        modId = modIdNumber;
        return true;
    }

    public static bool TryParseUserId(string? url, [NotNullWhen(true)] out string? gameDomain, out uint userId)
    {
        gameDomain = default;
        userId = default;

        if (!TryGetNexusModsPath(url, out var split))
            return false;

        if (split is not [var domain, var users, var userIdRaw])
            return false;

        if (!string.Equals(users, "users", StringComparison.OrdinalIgnoreCase))
            return false;

        if (!uint.TryParse(userIdRaw, out var userIdNumber))
            return false;

        gameDomain = domain.ToLowerInvariant();
        userId = userIdNumber;
        return true;
    }

    public static bool TryParseUsername(string? url, [NotNullWhen(true)] out string? username)
    {
        username = default;

        if (!TryGetNexusModsPath(url, out var split))
            return false;

        if (split is not [var profile, var usernameRaw, ..])
            return false;

        if (!string.Equals(profile, "profile", StringComparison.OrdinalIgnoreCase))
            return false;

        username = usernameRaw.ToLowerInvariant();
        return true;
    }
}