using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;

namespace BUTR.Site.NexusMods.Application.ModuleManifests;

internal static class ManifestFormats
{
    /// <summary>The manifest format a tenant's mods carry; null when the tenant's mods are not parsed at all.</summary>
    public static ManifestFormat? FromTenant(TenantId tenant)
    {
        if (tenant == TenantId.Bannerlord) return ManifestFormat.Bannerlord;
        if (tenant == TenantId.Rimworld) return ManifestFormat.Rimworld;
        if (tenant == TenantId.Valheim) return ManifestFormat.BepInEx;
        if (tenant == TenantId.Terraria) return ManifestFormat.Terraria;
        if (tenant == TenantId.StardewValley) return ManifestFormat.StardewValley;
        return null;
    }
}
