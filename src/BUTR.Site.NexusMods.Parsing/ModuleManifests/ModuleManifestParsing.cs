using BUTR.Site.NexusMods.Domain.Primitives;

using System.Buffers;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal static class ModuleManifestParsing
{
    /// <summary>
    /// Parses one manifest entry under the parser's <see cref="ManifestEntryLimits"/>. Never throws: a failure, including
    /// one in the entry's source, becomes a failed result. Manifests come back without NUL (Postgres rejects it in text
    /// and jsonb), and one with a blank module id is dropped as a failure.
    /// </summary>
    public static ModuleManifestParseResult Parse(IModuleManifestParser parser, Stream entry, long declaredSize = -1)
    {
        ModuleManifestParseResult result;
        Stream? owned = null;
        try
        {
            result = parser.Parse(Prepare(parser.EntryLimits, entry, declaredSize, out owned));
        }
        catch (Exception e)
        {
            return ModuleManifestParseResult.Failed(e);
        }
        finally
        {
            owned?.Dispose();
        }
        return Validate(result);
    }

    private static Stream Prepare(ManifestEntryLimits limits, Stream entry, long declaredSize, out Stream? owned)
    {
        owned = null;
        if (limits.MaxSize is not { } maxSize)
            return entry;

        if (!limits.RequiresSeekableStream)
            return owned = new LengthLimitedStream(entry, maxSize, leaveOpen: true);

        if (entry.CanSeek)
        {
            if (entry.Length - entry.Position > maxSize)
                throw new InvalidDataException($"Entry exceeds the {maxSize} byte limit.");
            return entry;
        }

        // Parsers read the buffer in place (MemoryStream.TryGetBuffer), so this is the entry's only copy.
        using var limited = new LengthLimitedStream(entry, maxSize, leaveOpen: true);
        if (declaredSize > 0 && declaredSize <= maxSize)
        {
            var exact = new byte[declaredSize];
            limited.ReadExactly(exact);
            if (limited.ReadByte() != -1)
                throw new InvalidDataException($"Entry is longer than its declared {declaredSize} bytes.");
            return owned = new MemoryStream(exact, 0, exact.Length, writable: false, publiclyVisible: true);
        }

        var buffer = new MemoryStream();
        limited.CopyTo(buffer);
        return owned = new MemoryStream(buffer.GetBuffer(), 0, (int) buffer.Length, writable: false, publiclyVisible: true);
    }

    private static ModuleManifestParseResult Validate(ModuleManifestParseResult result)
    {
        if (result.Manifests.Count == 0)
            return result;

        var manifests = new List<ParsedModuleManifest>(result.Manifests.Count);
        var blank = 0;
        foreach (var manifest in result.Manifests)
        {
            var clean = WithoutNul(manifest);
            if (string.IsNullOrWhiteSpace(clean.ModuleId.Value))
                blank++;
            else
                manifests.Add(clean);
        }

        var exception = result.Exception;
        if (blank > 0)
            exception ??= new InvalidOperationException(blank == 1 ? "The manifest has a blank module id." : $"{blank} manifests have a blank module id.");
        return new ModuleManifestParseResult { Manifests = manifests, Exception = exception };
    }

    internal static string RemoveNul(string value) => value.Contains('\0') ? value.Replace("\0", string.Empty, StringComparison.Ordinal) : value;

    private static ParsedModuleManifest WithoutNul(ParsedModuleManifest manifest)
    {
        var generic = manifest.GenericManifest;
        var moduleId = ModuleId.From(RemoveNul(manifest.ModuleId.Value));
        var version = ModuleVersion.From(RemoveNul(manifest.Version.Value));
        return manifest with
        {
            ModuleId = moduleId,
            Version = version,
            GenericManifest = generic with
            {
                ModuleId = moduleId,
                Name = RemoveNul(generic.Name),
                Version = version,
                Url = generic.Url is null ? null : RemoveNul(generic.Url),
            },
            FullManifest = WithoutNul(manifest.FullManifest),
        };
    }

    // A NUL in a JSON string serializes as the \u0000 escape; rewriting is skipped when that text is absent.
    private static JsonDocument WithoutNul(JsonDocument document)
    {
        if (!document.RootElement.GetRawText().Contains(@"\u0000", StringComparison.OrdinalIgnoreCase))
            return document;

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
            WriteWithoutNul(writer, document.RootElement);
        return JsonDocument.Parse(buffer.WrittenMemory);
    }

    private static void WriteWithoutNul(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(RemoveNul(property.Name));
                    WriteWithoutNul(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteWithoutNul(writer, item);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(RemoveNul(element.GetString()!));
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
