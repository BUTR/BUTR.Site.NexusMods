using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Parsing.Contracts;

/// <summary>
/// Writes long strings in segments. In one piece, the writer rents an escape buffer of up to six times the value's length
/// from the shared array pool, and the pool keeps such buffers: a few 8 MiB crash reports left the service holding
/// hundreds of MiB and failing the next large allocation under its container limit.
/// </summary>
internal sealed class SegmentedStringConverter : JsonConverter<string>
{
    // The writer asks for up to six bytes a character, so a segment stays below the large object heap threshold.
    private const int SegmentLength = 4 * 1024;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString();

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        if (value.Length <= SegmentLength)
        {
            writer.WriteStringValue(value);
            return;
        }

        var rest = value.AsSpan();
        while (rest.Length > SegmentLength)
        {
            // A surrogate pair stays in one segment.
            var length = char.IsHighSurrogate(rest[SegmentLength - 1]) ? SegmentLength - 1 : SegmentLength;
            writer.WriteStringValueSegment(rest[..length], isFinalSegment: false);
            rest = rest[length..];
        }
        writer.WriteStringValueSegment(rest, isFinalSegment: true);
    }
}
