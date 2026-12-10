using BUTR.Site.NexusMods.Shared.Helpers;

using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsModId;
using TValueType = Int32;

[ValueObject<TValueType>]
public readonly partial record struct NexusModsModId : IHasDefaultValue<TType>
{
    public static readonly TType None = new(0);

    public static TType DefaultValue => None;

    public static bool TryParseUrl(string? urlRaw, out TType modId)
    {
        modId = DefaultValue;

        if (!Uri.TryCreate(urlRaw, UriKind.Absolute, out var url))
            return false;

        if (!UrlHostUtils.IsHostOrSubdomainOf(url.Host, "nexusmods.com"))
            return false;

        if (url.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not [_, var mods, var modIdRaw, ..])
            return false;

        if (!string.Equals(mods, "mods", StringComparison.OrdinalIgnoreCase))
            return false;

        return TryParse(modIdRaw, out modId);
    }
}