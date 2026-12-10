using AsmResolver.DotNet;
using AsmResolver.IO;

using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal sealed record BepInExPluginManifest
{
    public required string Guid { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
}

internal sealed class BepInExModuleManifestParser : IModuleManifestParser
{
    private const string BepInPluginAttributeFullName = "BepInEx.BepInPlugin";

    public bool IsManifestFile(string filePathOrName) => ManifestFilePath.FileNameHasExtension(filePathOrName, ".dll");

    // AsmResolver reads the PE image at random offsets.
    public ManifestEntryLimits EntryLimits { get; } = ManifestEntryLimits.Buffered(ManifestSizeLimits.Assembly);

    public ModuleManifestParseResult Parse(Stream stream)
    {
        ModuleDefinition module;
        try
        {
            module = Load(stream);
        }
        catch (Exception)
        {
            return ModuleManifestParseResult.NotAManifest;
        }

        var manifests = new List<ParsedModuleManifest>();
        foreach (var type in module.GetAllTypes())
        {
            foreach (var attribute in type.CustomAttributes)
            {
                if (attribute.Type?.FullName != BepInPluginAttributeFullName) continue;

                var args = attribute.Signature?.FixedArguments;
                if (args is not { Count: >= 3 }) continue;

                var guid = args[0].Element?.ToString();
                var name = args[1].Element?.ToString();
                var version = args[2].Element?.ToString();
                if (string.IsNullOrEmpty(guid)) continue;

                var moduleId = ModuleId.From(guid);
                var moduleVersion = ModuleVersion.From(string.IsNullOrEmpty(version) ? "0.0.0" : version);
                var displayName = string.IsNullOrEmpty(name) ? guid : name;

                manifests.Add(ParsedModuleManifest.Create(
                    moduleId, moduleVersion, displayName,
                    isSingleplayer: true, isMultiplayer: true, url: null,
                    JsonSerializer.SerializeToDocument(new BepInExPluginManifest
                    {
                        Guid = guid,
                        Name = displayName,
                        Version = version ?? string.Empty,
                    }, ManifestSerializerContext.Default.BepInExPluginManifest)));
            }
        }

        return manifests.Count > 0 ? ModuleManifestParseResult.Success(manifests) : ModuleManifestParseResult.NotAManifest;
    }

    private static ModuleDefinition Load(Stream stream)
    {
        // The entry buffered by ModuleManifestParsing is read in place instead of copied again.
        if (stream is MemoryStream memory && memory.Position == 0 && memory.TryGetBuffer(out var segment) && segment.Offset == 0)
        {
            var reader = new BinaryStreamReader(new ByteArrayDataSource(segment.Array!), 0, 0, (uint) segment.Count);
            return ModuleDefinition.FromReader(reader);
        }

        return ModuleDefinition.FromBytes(ReadAll(stream));
    }

    private static byte[] ReadAll(Stream stream)
    {
        if (stream.CanSeek)
        {
            var bytes = new byte[stream.Length - stream.Position];
            stream.ReadExactly(bytes);
            return bytes;
        }

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
}