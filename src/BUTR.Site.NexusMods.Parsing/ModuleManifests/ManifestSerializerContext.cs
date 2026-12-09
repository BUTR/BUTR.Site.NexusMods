using Bannerlord.ModuleManager;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(ModuleInfoExtended))]
[JsonSerializable(typeof(TerrariaTmodManifest))]
[JsonSerializable(typeof(BepInExPluginManifest))]
[JsonSerializable(typeof(StardewValleyManifest))]
[JsonSerializable(typeof(RimworldModMetaData))]
internal sealed partial class ManifestSerializerContext : JsonSerializerContext;
