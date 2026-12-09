using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal sealed record StardewValleyManifest
{
    public required string UniqueId { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string? Author { get; init; }
    public required string? Description { get; init; }
    public required string? EntryDll { get; init; }
    public required string? MinimumApiVersion { get; init; }
    public required string[] UpdateKeys { get; init; }
}

internal sealed partial class StardewValleyModuleManifestParser : IModuleManifestParser
{
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip)]
    [JsonSerializable(typeof(SmapiManifestDto))]
    private sealed partial class SmapiJsonContext : JsonSerializerContext;

    public bool IsManifestFile(string filePathOrName) => ManifestFilePath.FileNameEquals(filePathOrName, "manifest.json");

    public ManifestEntryLimits EntryLimits { get; } = ManifestEntryLimits.Streamed(ManifestSizeLimits.Text);

    public ModuleManifestParseResult Parse(Stream stream)
    {
        SmapiManifestDto? dto;
        try
        {
            using var reader = new StreamReader(stream);
            dto = JsonSerializer.Deserialize(reader.ReadToEnd(), SmapiJsonContext.Default.SmapiManifestDto);
        }
        catch (Exception e)
        {
            return ModuleManifestParseResult.Failed(e);
        }

        if (dto is null || string.IsNullOrWhiteSpace(dto.UniqueID))
            return ModuleManifestParseResult.NotAManifest;

        var version = StringifyVersion(dto.Version);
        var minimumApiVersion = StringifyVersion(dto.MinimumApiVersion);

        var moduleId = ModuleId.From(dto.UniqueID);
        var moduleVersion = ModuleVersion.From(string.IsNullOrEmpty(version) ? "0.0.0" : version);
        var displayName = string.IsNullOrEmpty(dto.Name) ? dto.UniqueID : dto.Name;

        var manifest = ParsedModuleManifest.Create(
            moduleId, moduleVersion, displayName,
            isSingleplayer: true, isMultiplayer: false, url: null,
            JsonSerializer.SerializeToDocument(new StardewValleyManifest
            {
                UniqueId = dto.UniqueID,
                Name = displayName,
                Version = version,
                Author = dto.Author,
                Description = dto.Description,
                EntryDll = dto.EntryDll,
                MinimumApiVersion = minimumApiVersion,
                UpdateKeys = dto.UpdateKeys ?? [],
            }, ManifestSerializerContext.Default.StardewValleyManifest));
        return ModuleManifestParseResult.Success([manifest]);
    }

    private static string StringifyVersion(JsonElement version)
    {
        switch (version.ValueKind)
        {
            case JsonValueKind.String:
                return version.GetString() ?? string.Empty;
            case JsonValueKind.Object:
                int Part(string name) => version.TryGetProperty(name, out var p) && p.TryGetInt32(out var v) ? v : 0;
                var build = version.TryGetProperty("Build", out var b) ? b.GetString() : null;
                var core = $"{Part("MajorVersion")}.{Part("MinorVersion")}.{Part("PatchVersion")}";
                return string.IsNullOrEmpty(build) ? core : $"{core}-{build}";
            default:
                return string.Empty;
        }
    }

    private sealed record SmapiManifestDto
    {
        [JsonPropertyName("UniqueID")] public string? UniqueID { get; init; }
        [JsonPropertyName("Name")] public string? Name { get; init; }
        [JsonPropertyName("Version")] public JsonElement Version { get; init; }
        [JsonPropertyName("Author")] public string? Author { get; init; }
        [JsonPropertyName("Description")] public string? Description { get; init; }
        [JsonPropertyName("EntryDll")] public string? EntryDll { get; init; }
        [JsonPropertyName("MinimumApiVersion")] public JsonElement MinimumApiVersion { get; init; }
        [JsonPropertyName("UpdateKeys")] public string[]? UpdateKeys { get; init; }
    }
}