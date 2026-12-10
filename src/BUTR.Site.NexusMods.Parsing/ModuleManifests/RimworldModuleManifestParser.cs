using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal sealed record RimworldModDependency
{
    public required string PackageId { get; init; }
    public string? DisplayName { get; init; }
    public string? SteamWorkshopUrl { get; init; }
    public string? DownloadUrl { get; init; }
    public string[]? AlternativePackageIds { get; init; }
}

internal sealed record RimworldModMetaData
{
    public required string PackageId { get; init; }
    public required string Name { get; init; }
    public string? Author { get; init; }
    public string[]? Authors { get; init; }
    public string? Url { get; init; }
    public string? Description { get; init; }
    public Dictionary<string, string>? DescriptionsByVersion { get; init; }
    public string[]? SupportedVersions { get; init; }
    public string? ModVersion { get; init; }
    public RimworldModDependency[]? ModDependencies { get; init; }
    public Dictionary<string, RimworldModDependency[]>? ModDependenciesByVersion { get; init; }
    public string[]? LoadAfter { get; init; }
    public Dictionary<string, string[]>? LoadAfterByVersion { get; init; }
    public string[]? ForceLoadAfter { get; init; }
    public string[]? LoadBefore { get; init; }
    public Dictionary<string, string[]>? LoadBeforeByVersion { get; init; }
    public string[]? ForceLoadBefore { get; init; }
    public string[]? IncompatibleWith { get; init; }
    public Dictionary<string, string[]>? IncompatibleWithByVersion { get; init; }
    public JsonObject? AdditionalData { get; init; }
}

internal sealed class RimworldModuleManifestParser : IModuleManifestParser
{
    private static readonly HashSet<string> ModelledElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "packageId", "name", "author", "authors", "url", "description", "descriptionsByVersion",
        "supportedVersions", "modVersion", "modDependencies", "modDependenciesByVersion",
        "loadAfter", "loadAfterByVersion", "forceLoadAfter", "loadBefore", "loadBeforeByVersion",
        "forceLoadBefore", "incompatibleWith", "incompatibleWithByVersion",
    };

    private static readonly Regex StrayAmpersand = new(@"&(?!(?:amp|lt|gt|quot|apos|#[0-9]+|#x[0-9a-fA-F]+);)", RegexOptions.Compiled);

    public bool IsManifestFile(string filePathOrName) => ManifestFilePath.FileNameEquals(filePathOrName, "About.xml");

    public ManifestEntryLimits EntryLimits { get; } = ManifestEntryLimits.Streamed(ManifestSizeLimits.Text);

    public ModuleManifestParseResult Parse(Stream stream)
    {
        XmlDocument document;
        try
        {
            using var reader = new StreamReader(stream);
            document = ManifestXml.Load(StrayAmpersand.Replace(reader.ReadToEnd(), "&amp;"));
        }
        catch (Exception e)
        {
            return ModuleManifestParseResult.Failed(e);
        }

        if (document.DocumentElement is not { } root || !root.Name.Equals("ModMetaData", StringComparison.OrdinalIgnoreCase))
            return ModuleManifestParseResult.NotAManifest;

        var packageId = GetChildText(root, "packageId");
        var name = GetChildText(root, "name");
        if (string.IsNullOrWhiteSpace(packageId) && string.IsNullOrWhiteSpace(name))
            return ModuleManifestParseResult.NotAManifest;

        var idRaw = string.IsNullOrWhiteSpace(packageId) ? name! : packageId!.ToLowerInvariant();
        var displayName = string.IsNullOrWhiteSpace(name) ? packageId! : name!;
        var version = GetChildText(root, "modVersion");
        var url = GetChildText(root, "url");

        var moduleId = ModuleId.From(idRaw);
        var moduleVersion = ModuleVersion.From(string.IsNullOrWhiteSpace(version) ? "0.0.0" : version!);

        var metaData = new RimworldModMetaData
        {
            PackageId = string.IsNullOrWhiteSpace(packageId) ? displayName : packageId!,
            Name = displayName,
            Author = GetChildText(root, "author"),
            Authors = GetChildList(root, "authors"),
            Url = url,
            Description = GetChildText(root, "description"),
            DescriptionsByVersion = GetTextByVersion(root, "descriptionsByVersion"),
            SupportedVersions = GetChildList(root, "supportedVersions"),
            ModVersion = version,
            ModDependencies = GetDependencies(GetChild(root, "modDependencies")),
            ModDependenciesByVersion = GetDependenciesByVersion(root, "modDependenciesByVersion"),
            LoadAfter = GetChildList(root, "loadAfter"),
            LoadAfterByVersion = GetListByVersion(root, "loadAfterByVersion"),
            ForceLoadAfter = GetChildList(root, "forceLoadAfter"),
            LoadBefore = GetChildList(root, "loadBefore"),
            LoadBeforeByVersion = GetListByVersion(root, "loadBeforeByVersion"),
            ForceLoadBefore = GetChildList(root, "forceLoadBefore"),
            IncompatibleWith = GetChildList(root, "incompatibleWith"),
            IncompatibleWithByVersion = GetListByVersion(root, "incompatibleWithByVersion"),
            AdditionalData = GetAdditionalData(root),
        };

        var manifest = ParsedModuleManifest.Create(
            moduleId, moduleVersion, displayName,
            isSingleplayer: true, isMultiplayer: false, url: string.IsNullOrWhiteSpace(url) ? null : url,
            JsonSerializer.SerializeToDocument(metaData, ManifestSerializerContext.Default.RimworldModMetaData));
        return ModuleManifestParseResult.Success([manifest]);
    }

    private static XmlElement? GetChild(XmlElement parent, string name)
    {
        foreach (var node in parent.ChildNodes)
            if (node is XmlElement element && element.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return element;
        return null;
    }

    private static IEnumerable<XmlElement> ChildElements(XmlElement parent)
    {
        foreach (var node in parent.ChildNodes)
            if (node is XmlElement element)
                yield return element;
    }

    private static IEnumerable<XmlElement> ListItems(XmlElement parent) =>
        ChildElements(parent).Where(x => x.Name.Equals("li", StringComparison.OrdinalIgnoreCase));

    private static string? GetChildText(XmlElement parent, string name) => GetChild(parent, name)?.InnerText.Trim();

    private static string[]? GetChildList(XmlElement parent, string name)
    {
        if (GetChild(parent, name) is not { } list)
            return null;
        return ListItems(list).Select(x => x.InnerText.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
    }

    private static RimworldModDependency[]? GetDependencies(XmlElement? list)
    {
        if (list is null)
            return null;
        return ListItems(list).Select(li => new RimworldModDependency
        {
            PackageId = GetChildText(li, "packageId") ?? string.Empty,
            DisplayName = GetChildText(li, "displayName"),
            SteamWorkshopUrl = GetChildText(li, "steamWorkshopUrl"),
            DownloadUrl = GetChildText(li, "downloadUrl"),
            AlternativePackageIds = GetChildList(li, "alternativePackageIds"),
        }).ToArray();
    }

    private static Dictionary<string, string[]>? GetListByVersion(XmlElement root, string name)
    {
        if (GetChild(root, name) is not { } container)
            return null;
        var result = new Dictionary<string, string[]>();
        foreach (var version in ChildElements(container))
            result[StripVersionPrefix(version.Name)] = ListItems(version).Select(x => x.InnerText.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        return result.Count > 0 ? result : null;
    }

    private static Dictionary<string, RimworldModDependency[]>? GetDependenciesByVersion(XmlElement root, string name)
    {
        if (GetChild(root, name) is not { } container)
            return null;
        var result = new Dictionary<string, RimworldModDependency[]>();
        foreach (var version in ChildElements(container))
            result[StripVersionPrefix(version.Name)] = GetDependencies(version) ?? [];
        return result.Count > 0 ? result : null;
    }

    private static Dictionary<string, string>? GetTextByVersion(XmlElement root, string name)
    {
        if (GetChild(root, name) is not { } container)
            return null;
        var result = new Dictionary<string, string>();
        foreach (var version in ChildElements(container))
            result[StripVersionPrefix(version.Name)] = version.InnerText.Trim();
        return result.Count > 0 ? result : null;
    }

    private static string StripVersionPrefix(string elementName) =>
        elementName.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? elementName[1..] : elementName;

    private static JsonObject? GetAdditionalData(XmlElement root)
    {
        JsonObject? extra = null;
        foreach (var child in ChildElements(root))
        {
            if (ModelledElements.Contains(child.Name))
                continue;
            extra ??= new JsonObject();
            extra[child.Name] = XmlElementToJson(child);
        }
        return extra;
    }

    private static JsonNode XmlElementToJson(XmlElement element)
    {
        var children = ChildElements(element).ToList();
        var attributes = CollectAttributes(element);

        if (children.Count == 0)
        {
            var text = JsonValue.Create(element.InnerText.Trim());
            if (attributes is null)
                return text;
            attributes["$value"] = text;
            return attributes;
        }

        if (children.TrueForAll(c => c.Name.Equals("li", StringComparison.OrdinalIgnoreCase)))
        {
            var array = new JsonArray();
            foreach (var li in children)
                array.Add(XmlElementToJson(li));
            if (attributes is null)
                return array;
            attributes["$list"] = array;
            return attributes;
        }

        var obj = attributes ?? new JsonObject();
        foreach (var child in children)
        {
            var value = XmlElementToJson(child);
            if (obj.TryGetPropertyValue(child.Name, out var existing) && existing is not null)
                obj[child.Name] = existing is JsonArray arr ? Append(arr, value) : new JsonArray(existing.DeepClone(), value);
            else
                obj[child.Name] = value;
        }
        return obj;
    }

    private static JsonArray Append(JsonArray array, JsonNode value)
    {
        array.Add(value);
        return array;
    }

    private static JsonObject? CollectAttributes(XmlElement element)
    {
        JsonObject? result = null;
        foreach (XmlAttribute attr in element.Attributes)
        {
            if (attr.Name.Equals("xmlns", StringComparison.OrdinalIgnoreCase) || attr.Prefix == "xmlns")
                continue;
            result ??= new JsonObject();
            result["@" + attr.Name] = attr.Value;
        }
        return result;
    }
}