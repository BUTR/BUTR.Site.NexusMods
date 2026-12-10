using Bannerlord.ModuleManager;

using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;
using System.Xml;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal sealed class BannerlordModuleManifestParser : IModuleManifestParser
{
    public bool IsManifestFile(string filePathOrName) => ManifestFilePath.FileNameEquals(filePathOrName, "SubModule.xml");

    public ManifestEntryLimits EntryLimits { get; } = ManifestEntryLimits.Streamed(ManifestSizeLimits.Text);

    public ModuleManifestParseResult Parse(Stream stream)
    {
        try
        {
            // The XML is read into a string first; loading XmlDocument directly from the stream fails intermittently.
            using var reader = new StreamReader(stream);
            var document = ManifestXml.Load(reader.ReadToEnd());

            if (ModuleInfoExtended.FromXml(document) is not { } moduleInfo)
                return ModuleManifestParseResult.Failed(new InvalidOperationException("SubModule.xml did not yield a module."));

            // FromXml discards TryParse's result and falls back to ApplicationVersion.Empty, which would be recorded
            // as a real release version. A module whose Version attribute does not parse is a broken manifest, not
            // a v0 release.
            var rawVersion = document.SelectSingleNode("Module/Version")?.Attributes?["value"]?.InnerText;
            if (!ApplicationVersion.TryParse(rawVersion, out _))
                return ModuleManifestParseResult.Failed(new InvalidOperationException($"SubModule.xml for '{moduleInfo.Id}' has a malformed Version '{rawVersion}'."));

            var moduleId = ModuleId.From(moduleInfo.Id);
            var moduleVersion = ModuleVersion.From(moduleInfo.Version.ToString());

            var manifest = ParsedModuleManifest.Create(
                moduleId, moduleVersion, moduleInfo.Name,
                isSingleplayer: moduleInfo.IsSingleplayerModule, isMultiplayer: moduleInfo.IsMultiplayerModule, url: moduleInfo.Url,
                JsonSerializer.SerializeToDocument(moduleInfo, ManifestSerializerContext.Default.ModuleInfoExtended),
                isOfficial: moduleInfo.IsOfficial);
            return ModuleManifestParseResult.Success([manifest]);
        }
        catch (Exception e)
        {
            return ModuleManifestParseResult.Failed(e);
        }
    }
}