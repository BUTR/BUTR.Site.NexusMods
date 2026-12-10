using BUTR.Site.NexusMods.Shared.Helpers;

using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsGameDomain;
using TValueType = String;

[ValueObject<TValueType>(deserializationStrictness: DeserializationStrictness.AllowKnownInstances)]
public readonly partial record struct NexusModsGameDomain : IHasDefaultValue<TType>, IHasMaxLength
{
    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static readonly TType None = new(string.Empty);
    public static readonly TType Bannerlord = new(TenantUtils.BannerlordNexusModsGameDomain);
    public static readonly TType Rimworld = new(TenantUtils.RimworldNexusModsGameDomain);
    public static readonly TType StardewValley = new(TenantUtils.StardewValleyNexusModsGameDomain);
    public static readonly TType Valheim = new(TenantUtils.ValheimNexusModsGameDomain);
    public static readonly TType Terraria = new(TenantUtils.TerrariaNexusModsGameDomain);

    public static TType DefaultValue => None;

    public static IEnumerable<TType> Values
    {
        get
        {
            yield return Bannerlord;
            yield return Rimworld;
            yield return StardewValley;
            yield return Valheim;
            yield return Terraria;
        }
    }

    public static bool TryParse(TValueType urlRaw, out TType gameDomain)
    {
        gameDomain = DefaultValue;

        if (!Uri.TryCreate(urlRaw, UriKind.Absolute, out var url))
            return false;

        if (!UrlHostUtils.IsHostOrSubdomainOf(url.Host, "nexusmods.com"))
            return false;

        if (url.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not [var gameDomainStr, ..])
            return false;

        gameDomain = From(gameDomainStr);
        return true;
    }

    public static TType FromGameDomain(TValueType gameDomain)
    {
        foreach (var nexusModsGameDomain in Values)
        {
            if (nexusModsGameDomain.Value == gameDomain)
                return nexusModsGameDomain;
        }

        return None;
    }

    public TenantId ToTenant() => TenantUtils.FromGameDomainToTenant(this);
}