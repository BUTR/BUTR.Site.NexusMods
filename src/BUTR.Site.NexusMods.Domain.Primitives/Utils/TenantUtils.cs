using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Shared.Helpers;

public static class TenantUtils
{
    public const int BannerlordId = 1;
    public const string BannerlordName = "Mount & Blade II: Bannerlord";
    public const string BannerlordNexusModsGameDomain = "mountandblade2bannerlord";
    public const int BannerlordNexusModsId = 3174;
    public static readonly uint[] BannerlordSteamAppId = [261550];
    public static readonly uint[] BannerlordSteamWorkshopAppIds = [261550];
    public static readonly uint[] BannerlordGOGId = [1802539526, 1564781494];

    public const int RimworldId = 2;
    public const string RimworldName = "Rimworld";
    public const string RimworldNexusModsGameDomain = "rimworld";
    public const int RimworldNexusModsId = 424;
    public static readonly uint[] RimworldSteamAppId = [294100];
    public static readonly uint[] RimworldSteamWorkshopAppIds = [294100];
    public static readonly uint[] RimworldGOGId = [1094900565];

    public const int StardewValleyId = 3;
    public const string StardewValleyName = "Stardew Valley";
    public const string StardewValleyNexusModsGameDomain = "stardewvalley";
    public const int StardewValleyNexusModsId = 1303;
    public static readonly uint[] StardewValleySteamAppIds = [413150];
    public static readonly uint[] StardewValleySteamWorkshopAppIds = [];
    public static readonly uint[] StardewValleyGOGIds = [1453375253];

    public const int ValheimId = 4;
    public const string ValheimName = "Valheim";
    public const string ValheimNexusModsGameDomain = "valheim";
    public const int ValheimNexusModsId = 3667;
    public static readonly uint[] ValheimNexusSteamAppIds = [892970];
    public static readonly uint[] ValheimSteamWorkshopAppIds = [];
    public static readonly uint[] ValheimGOGIds = [];


    public const int TerrariaId = 5;
    public const string TerrariaName = "Terraria";
    public const string TerrariaNexusModsGameDomain = "terraria";
    public const int TerrariaNexusModsId = 549;
    public static readonly uint[] TerrariaNexusSteamAppIds = [105600];
    public const uint TModLoaderSteamAppId = 1281930;
    public static readonly uint[] TerrariaSteamWorkshopAppIds = [TModLoaderSteamAppId];
    public static readonly uint[] TerrariaGOGIds = [1207665503];

    private sealed record TenantMetadata(TenantId Id, string Name, NexusModsGameDomain NexusModsGameDomain, int NexusModsId, uint[] SteamAppIds, uint[] SteamWorkshopAppIds, uint[] GOGIds);

    private static readonly List<TenantMetadata> TenantMetadatas = new()
    {
        new(TenantId.Bannerlord, BannerlordName, NexusModsGameDomain.Bannerlord, BannerlordNexusModsId, BannerlordSteamAppId, BannerlordSteamWorkshopAppIds, BannerlordGOGId),
        new(TenantId.Rimworld, RimworldName, NexusModsGameDomain.Rimworld, RimworldNexusModsId, RimworldSteamAppId, RimworldSteamWorkshopAppIds, RimworldGOGId),
        new(TenantId.StardewValley, StardewValleyName, NexusModsGameDomain.StardewValley, StardewValleyNexusModsId, StardewValleySteamAppIds, StardewValleySteamWorkshopAppIds, StardewValleyGOGIds),
        new(TenantId.Valheim, ValheimName, NexusModsGameDomain.Valheim, ValheimNexusModsId, ValheimNexusSteamAppIds, ValheimSteamWorkshopAppIds, ValheimGOGIds),
        new(TenantId.Terraria, TerrariaName, NexusModsGameDomain.Terraria, TerrariaNexusModsId, TerrariaNexusSteamAppIds, TerrariaSteamWorkshopAppIds, TerrariaGOGIds),
    };

    public static TenantId FromGameDomainToTenant(NexusModsGameDomain gameDomain) => TenantMetadatas.Find(x => x.NexusModsGameDomain == gameDomain)?.Id ?? TenantId.None;
    public static NexusModsGameDomain FromTenantToGameDomain(TenantId tenant) => TenantMetadatas.Find(x => x.Id == tenant)?.NexusModsGameDomain ?? NexusModsGameDomain.None;
    public static string? FromTenantToName(TenantId tenant) => TenantMetadatas.Find(x => x.Id == tenant)?.Name;
    public static int? FromTenantToNexusModsId(TenantId tenant) => TenantMetadatas.Find(x => x.Id == tenant)?.NexusModsId;
    public static uint[] FromTenantToSteamAppIds(TenantId tenant) => TenantMetadatas.Find(x => x.Id == tenant)?.SteamAppIds ?? [];
    public static uint[] FromTenantToSteamWorkshopAppIds(TenantId tenant) => TenantMetadatas.Find(x => x.Id == tenant)?.SteamWorkshopAppIds ?? [];
    public static uint[] FromTenantToGOGIds(TenantId tenant) => TenantMetadatas.Find(x => x.Id == tenant)?.GOGIds ?? [];
}