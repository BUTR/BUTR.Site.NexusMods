using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;

using Microsoft.Extensions.Logging.Abstractions;

using NodaTime;

using System.Security.Cryptography;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// The split parse (plain data from the untrusted side, entities on the server) against what the old in-process parsers
// (entities straight from the upstream model) produced for the same input. Fixtures/Snapshots holds the old path's
// output, taken by running both side by side before it was removed: per case the outcome and the SHA-256 of the entity
// snapshot, and the full snapshots of the three fixtures.
public sealed class CrashReportParityTests
{
    private static readonly Instant Date = Instant.FromUtc(2026, 12, 1, 10, 30);
    private static readonly CrashReportUrl Url = CrashReportUrl.From("https://crash.example/FIXTURE0001");

    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CrashReport", "Fixtures", name));

    // The reader takes UTF-8 as downloaded or posted; the fixtures and cases are text.
    public static CrashReportParseResponse Read(byte version, string content) =>
        CrashReportReader.Read(CrashReportParser.Parsers, version, Encoding.UTF8.GetBytes(content), CancellationToken.None);

    private static (CrashReportParseOutcome Outcome, string Snapshot) New(byte version, string content, string fileId)
    {
        // The server keeps its byte cap on download and request; the library's own cap backs it up.
        if (Encoding.UTF8.GetByteCount(content) > CrashReportContent.MaxLength)
            return (CrashReportParseOutcome.ParseFailed, CrashReportEntitySnapshot.Describe(null));
        var response = Read(version, content);
        var outcome = CrashReportParseResults.ToEntity(NullLogger.Instance, response, TenantId.Bannerlord, CrashReportFileId.From(fileId), Url, Date, version, out var entity);
        return (outcome, CrashReportEntitySnapshot.Describe(entity));
    }

    public static IEnumerable<object[]> Cases()
    {
        var v12 = Fixture("v12.html");
        var v13 = Fixture("v13.json");
        var v14 = Fixture("v14.json");

        yield return new object[] { "v12 legacy HTML", (byte) 12, v12 };
        yield return new object[] { "v11 legacy HTML", (byte) 11, v12 };
        yield return new object[] { "v0 legacy HTML", (byte) 0, v12 };
        yield return new object[] { "v13 JSON", (byte) 13, v13 };
        yield return new object[] { "v14 JSON", (byte) 14, v14 };
        yield return new object[] { "v14 JSON without id", (byte) 14, v14.Replace("0193b2c4-5d6e-7f80-9a1b-2c3d4e5f6a7b", "00000000-0000-0000-0000-000000000000") };
        yield return new object[] { "v13 JSON without id", (byte) 13, v13.Replace("6f1c2d3e-4b5a-4c6d-8e9f-0a1b2c3d4e5f", "00000000-0000-0000-0000-000000000000") };
        yield return new object[] { "legacy HTML without id", (byte) 12, v12.Replace("3e5f7a9b-1c2d-4e6f-8a0b-1c2d3e4f5a6b", "not-a-guid") };
        yield return new object[] { "v14 content sent as v13", (byte) 13, v14 };
        yield return new object[] { "v13 content sent as v14", (byte) 14, v13 };
        yield return new object[] { "JSON sent as HTML", (byte) 12, v14 };
        yield return new object[] { "malformed JSON", (byte) 14, "{\"id\":" };
        yield return new object[] { "not JSON", (byte) 13, "not json at all" };
        yield return new object[] { "JSON null", (byte) 14, "null" };
        yield return new object[] { "JSON array", (byte) 14, "[]" };
        yield return new object[] { "empty object", (byte) 14, "{}" };
        yield return new object[] { "truncated HTML", (byte) 12, v12[..(v12.Length / 2)] };
        yield return new object[] { "plain text as HTML", (byte) 12, "no html here" };
        yield return new object[] { "unhandled version", (byte) 15, v14 };
        yield return new object[] { "unhandled version 255", (byte) 255, "x" };
        yield return new object[] { "NUL-laden v14", (byte) 14, v14.Replace("Prefab 'ClanScreen'", "Pre\0fab \\u0000'Clan\\\\u0000Screen'").Replace("\"name\": \"UIExtenderEx\"", "\"name\": \"UI\\u0000Ext\0ender\"") };
        yield return new object[] { "NUL-laden v12", (byte) 12, v12.Replace("Name: Harmony<br>", "Name: Har\0mony<br>") };
        yield return new object[] { "null metadata entry", (byte) 14, v14.Replace("{ \"key\": \"Steam\", \"value\": \"true\" }", "null") };
        yield return new object[] { "null module metadata entry", (byte) 13, v13.Replace("{ \"key\": \"METADATA:MANAGED_BY_VORTEX\", \"value\": \"true\" }", "null") };
        yield return new object[] { "no modules", (byte) 14, v14.Replace("\"modules\": [", "\"modulesX\": [") };
        yield return new object[] { "no involved modules", (byte) 14, v14.Replace("\"involvedModules\": [", "\"involvedModulesX\": [") };
        yield return new object[] { "module without id", (byte) 13, v13.Replace("\"id\": \"SandBoxCore\",", string.Empty) };
        yield return new object[] { "overlong module id", (byte) 13, v13.Replace("\"id\": \"SandBoxCore\"", $"\"id\": \"{new string('m', 300)}\"") };
        yield return new object[] { "exception without type", (byte) 13, v13.Replace("\"type\": \"System.MissingMethodException\",", string.Empty) };
        yield return new object[] { "no exception", (byte) 14, v14.Replace("\"exception\": {", "\"exceptionX\": {") };
        yield return new object[] { "no metadata", (byte) 14, v14.Replace("\"metadata\": {", "\"metadataX\": {") };
        yield return new object[] { "overlong game version", (byte) 14, v14.Replace("v1.2.12.77991", new string('9', 100)) };
        yield return new object[] { "deep chain", (byte) 14, DeepChain(14, 70) };
        yield return new object[] { "chain at the cap", (byte) 13, DeepChain(13, 50) };
        yield return new object[] { "large v14 just under the cap", (byte) 14, Padded(v14, CrashReportContent.MaxLength - 64) };
        yield return new object[] { "oversized v14", (byte) 14, Padded(v14, CrashReportContent.MaxLength + 1) };
        yield return new object[] { "large legacy HTML", (byte) 12, v12.Replace("Message: Could not load type", "Message: " + new string('x', 4 * 1024 * 1024) + " Could not load type") };
    }

    // A v14 report padded with message text to the given UTF-8 size.
    internal static string Padded(string v14, int size)
    {
        var at = v14.IndexOf("Prefab 'ClanScreen'", StringComparison.Ordinal);
        var padding = size - Encoding.UTF8.GetByteCount(v14);
        return v14[..at] + new string('p', padding) + v14[at..];
    }

    internal static string DeepChain(int version, int innerCount)
    {
        var exception = "null";
        for (var i = innerCount; i >= 0; i--)
            exception = $$"""{"type":"E{{i}}","message":"m","callStack":"s","sourceModuleId":"M{{i % 3}}","innerException":{{exception}},"additionalMetadata":[]}""";
        return $$"""
            {"id":"0190a1b2-0000-7000-8000-000000000001","version":{{version}},"exception":{{exception}},
             "metadata":{"gameName":"Bannerlord","gameVersion":"e1.2.3","additionalMetadata":[]},
             "modules":[],"involvedModules":[],"enhancedStacktrace":[],"assemblies":[],"harmonyPatches":[],"additionalMetadata":[]}
            """;
    }

    private static readonly Dictionary<string, (string Outcome, string Hash)> Golden = File
        .ReadAllLines(Path.Combine(AppContext.BaseDirectory, "CrashReport", "Fixtures", "Snapshots", "parity.txt"))
        .Select(x => x.Split('|'))
        .ToDictionary(x => $"{x[0]}|{x[1]}", x => (x[2], x[3]));

    private static string Hash(string snapshot) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)));

    [Theory]
    [MemberData(nameof(Cases))]
    public void NewPath_MapsTheSameEntitiesAsTheOldOne(string name, byte version, string content)
    {
        foreach (var fileId in new[] { "FIXTURE0001", "LEGACY08" })
        {
            var (outcome, snapshot) = New(version, content, fileId);
            var (oldOutcome, oldHash) = Golden[$"{name}|{fileId}"];

            Assert.True(oldOutcome == outcome.ToString(), $"{name}: old {oldOutcome}, new {outcome}");
            Assert.True(oldHash == Hash(snapshot), $"{name} ({fileId}) maps to other entities than the old path did:\n{snapshot}");
        }
    }

    [Theory]
    [InlineData((byte) 12, "v12.html", "v12-legacy-HTML.snapshot.txt")]
    [InlineData((byte) 13, "v13.json", "v13-JSON.snapshot.txt")]
    [InlineData((byte) 14, "v14.json", "v14-JSON.snapshot.txt")]
    public void Fixtures_MapToTheOldEntitiesExactly(byte version, string fixture, string snapshot)
    {
        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CrashReport", "Fixtures", "Snapshots", snapshot)).Replace("\r\n", "\n");

        Assert.Equal(expected, New(version, Fixture(fixture), "FIXTURE0001").Snapshot);
    }

    [Fact]
    public void Fixtures_ParseIntoRichReports()
    {
        foreach (var (version, name) in new[] { ((byte) 12, "v12.html"), ((byte) 13, "v13.json"), ((byte) 14, "v14.json") })
        {
            var response = Read(version, Fixture(name));
            Assert.True(response.Report is not null, $"{name}: {response.Failure?.Type}: {response.Failure?.Message}");
            var (outcome, snapshot) = New(version, Fixture(name), "FIXTURE0001");
            Assert.True(outcome == CrashReportParseOutcome.Parsed, $"{name}: {outcome}");
            Assert.Contains("Module[2]", snapshot);
            Assert.Contains("Exception[1]", snapshot);
            Assert.Contains("NexusModsMod", snapshot);
        }
    }
}
