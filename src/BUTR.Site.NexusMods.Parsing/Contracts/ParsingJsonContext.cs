using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Parsing.Contracts;

/// <summary>The wire format between the server and the parsing service.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true, MaxDepth = 128)]
[JsonSerializable(typeof(NexusModsParseRequest))]
[JsonSerializable(typeof(SteamWorkshopParseRequest))]
[JsonSerializable(typeof(ModParseResponse))]
[JsonSerializable(typeof(CrashReportParseResponse))]
public sealed partial class ParsingJsonContext : JsonSerializerContext
{
    private static JsonTypeInfo<CrashReportParseResponse>? _crashReportAnswer;

    // Built on first use: a static initializer here could run before the generated Default exists.
    private static JsonTypeInfo<CrashReportParseResponse> CrashReportAnswer => _crashReportAnswer ??= (JsonTypeInfo<CrashReportParseResponse>)
        new JsonSerializerOptions(Default.Options) { Converters = { new SegmentedStringConverter() } }.GetTypeInfo(typeof(CrashReportParseResponse));

    /// <summary>
    /// A crash report answer as the service sends it, for any reader of the default options. Every text of the report is
    /// in it, so it is written into small unpooled chunks, long strings in segments, and without escaping angle brackets,
    /// ampersands or non-ASCII text: only the server's JSON reader consumes it, never a page, and escaped, a report's
    /// text grows up to six times.
    /// </summary>
    public static ReadOnlySequence<byte> SerializeCrashReportAnswer(CrashReportParseResponse response)
    {
        var buffer = new ChunkedBufferWriter();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, MaxDepth = 128 }))
            JsonSerializer.Serialize(writer, response, CrashReportAnswer);
        return buffer.ToSequence();
    }
}
