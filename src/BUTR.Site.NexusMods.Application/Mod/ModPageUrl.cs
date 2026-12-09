using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Application.Mod;

/// <summary>A mod's page on its provider; mirrors the frontend's <c>sourceUrl</c>.</summary>
internal static partial class ModPageUrl
{
    [GeneratedRegex("^[^/]+/[^/]+$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnerRepo();

    // GitHub listings are keyed by numeric repository id, so the page comes from an "owner/repo" listing name.
    public static string? Of(TenantId tenant, ModProviderType provider, string modId, string? name) => provider switch
    {
        ModProviderType.NexusModsMod => $"https://www.nexusmods.com/{(string) tenant.ToGameDomain()}/mods/{modId}",
        ModProviderType.SteamWorkshopItem => $"https://steamcommunity.com/sharedfiles/filedetails/?id={modId}",
        ModProviderType.GitHubRepository when name is not null && OwnerRepo().IsMatch(name) => $"https://github.com/{name}",
        _ => null,
    };
}
