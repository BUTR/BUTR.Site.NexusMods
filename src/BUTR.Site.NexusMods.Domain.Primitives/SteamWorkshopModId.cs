using System.Globalization;

using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = SteamWorkshopModId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct SteamWorkshopModId : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType None = new(string.Empty);

    public static TType DefaultValue => None;

    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static bool TryParseUrl(string? urlRaw, out TType modId)
    {
        modId = DefaultValue;

        if (!Uri.TryCreate(urlRaw, UriKind.Absolute, out var url))
            return false;

        if (!url.Host.EndsWith("steamcommunity.com"))
            return false;

        if (url.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not [_, var mods, var modIdRaw, ..])
            return false;

        if (!string.Equals(mods, "mods", StringComparison.OrdinalIgnoreCase))
            return false;

        return TryParse(modIdRaw, CultureInfo.InvariantCulture, out modId);
    }
}