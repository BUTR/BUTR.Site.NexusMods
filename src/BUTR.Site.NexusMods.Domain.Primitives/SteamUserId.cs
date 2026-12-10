using BUTR.Site.NexusMods.Shared.Helpers;

using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = SteamUserId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct SteamUserId : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType None = new(string.Empty);

    public static TType DefaultValue => None;

    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static bool TryParse(TValueType url, out TType steamId)
    {
        steamId = None;

        if (!url.Contains("steamcommunity.com/", StringComparison.OrdinalIgnoreCase))
            return false;

        var str1 = url.ToLowerInvariant().Split("steamcommunity.com/");
        if (str1.Length != 2)
            return false;

        var split = str1[1].Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (split.Length != 3)
            return false;

        steamId = From(split[2]);
        return true;
    }

    public static bool TryParse(Dictionary<string, string> openId2Metadata, out TType steamId)
    {
        steamId = None;

        if (!openId2Metadata.TryGetValue("openid.claimed_id", out var claimedId))
            return false;

        if (!SteamUtils.TryParse(claimedId, out var steamIdRaw))
            return false;

        steamId = From(steamIdRaw);
        return true;
    }
}