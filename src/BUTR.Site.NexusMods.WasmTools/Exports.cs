using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.WasmTools;

// JS-callable surface for the Bannerlord assembly tools: string extraction via AssemblyReader and an
// in-place string editor (ldstr operands, literal field constants) that re-emits the assembly.
[SupportedOSPlatform("browser")]
public static partial class Exports
{
    // [{ key, original, translation }]: TaleWorlds localization entries.
    [JSExport]
    public static string ParseLocalizations(byte[] assembly)
    {
        var rows = AssemblyReader.ParseAssemblyLocalizations(assembly)
            .Select(e => new LocRow(e.Id, e.Original, ""))
            .ToList();
        return JsonSerializer.Serialize(rows, WasmJsonContext.Default.ListLocRow);
    }

    // [{ assembly, text }]: every string literal (for CSV export).
    [JSExport]
    public static string ParseAllStrings(byte[] assembly)
    {
        var rows = AssemblyReader.ParseAssemblyStrings(assembly)
            .Select(s => new ParserRow(s.Owner, s.Text))
            .ToList();
        return JsonSerializer.Serialize(rows, WasmJsonContext.Default.ListParserRow);
    }

    // [{ assembly, text, location }]: editable literals with an addressable location.
    [JSExport]
    public static string ExtractEditableStrings(byte[] assembly)
    {
        var module = AssemblyReader.Read(assembly);
        var name = module.Assembly?.Name?.Value ?? module.Name?.Value ?? "";
        var rows = AssemblyReader.EditableStrings(module)
            .Where(s => !string.IsNullOrEmpty(s.Text) && !LocalizationUtils.TryParseTranslationString(s.Text, out _, out _))
            .Select(s => new EditorRow(name, s.Text, s.Location))
            .ToList();
        return JsonSerializer.Serialize(rows, WasmJsonContext.Default.ListEditorRow);
    }

    // Applies { location: text } edits and re-emits the assembly bytes. Nothing is resolved; attribute blobs and
    // the bodies of methods without an edit are copied as-is.
    [JSExport]
    public static byte[] ApplyStringEdits(byte[] assembly, string editsJson)
    {
        var edits = JsonSerializer.Deserialize(editsJson, WasmJsonContext.Default.ListEditorRow) ?? new();
        var byLocation = new Dictionary<string, string>();
        foreach (var edit in edits)
            byLocation[edit.location] = edit.text;
        var editedMethods = byLocation.Keys
            .Select(l => l.LastIndexOf("+IL_", StringComparison.Ordinal) is var i and >= 0 ? l[..i] : null)
            .OfType<string>()
            .ToHashSet();

        var module = AssemblyReader.Read(assembly);
        foreach (var str in AssemblyReader.EditableStrings(module, editedMethods.Contains))
            if (byLocation.TryGetValue(str.Location, out var replacement))
                str.Replace(replacement);

        return AssemblyWriter.Write(module);
    }
}

internal record LocRow(string key, string original, string translation);
internal record ParserRow(string assembly, string text);
internal record EditorRow(string assembly, string text, string location);

// Trim-safe (source-generated) JSON for the export payloads; PublishTrimmed
// would strip the reflection-based serializer's metadata.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<LocRow>))]
[JsonSerializable(typeof(List<ParserRow>))]
[JsonSerializable(typeof(List<EditorRow>))]
internal partial class WasmJsonContext : JsonSerializerContext;