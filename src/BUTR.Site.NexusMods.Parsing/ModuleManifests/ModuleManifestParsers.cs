using BUTR.Site.NexusMods.Parsing.Contracts;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal static class ModuleManifestParsers
{
    public static IModuleManifestParser Create(ManifestFormat format) => format switch
    {
        ManifestFormat.Bannerlord => new BannerlordModuleManifestParser(),
        ManifestFormat.Rimworld => new RimworldModuleManifestParser(),
        ManifestFormat.BepInEx => new BepInExModuleManifestParser(),
        ManifestFormat.Terraria => new TerrariaModuleManifestParser(),
        ManifestFormat.StardewValley => new StardewValleyModuleManifestParser(),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown manifest format."),
    };

    public static ParsedManifestModel ToModel(ParsedModuleManifest manifest) => new()
    {
        ModuleId = manifest.ModuleId.Value,
        Version = manifest.Version.Value,
        Name = manifest.GenericManifest.Name,
        Url = manifest.GenericManifest.Url,
        IsOfficial = manifest.GenericManifest.IsOfficial,
        IsSingleplayer = manifest.GenericManifest.IsSingleplayer,
        IsMultiplayer = manifest.GenericManifest.IsMultiplayer,
        Manifest = manifest.FullManifest.RootElement.Clone(),
    };
}
