using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;

using Microsoft.Extensions.Logging.Abstractions;

using NodaTime;

using System.Net;
using System.Text;
using System.Text.Json;
using System.Buffers;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// The crash report contract on the wire, and the server reading a worker's answer as untrusted input.
public sealed class CrashReportParseResultsTests
{
    private static readonly CrashReportFileId FileId = CrashReportFileId.From("RESULTS0001");
    private static readonly CrashReportUrl Url = CrashReportUrl.From("https://crash.example/RESULTS0001");

    private static CrashReportParseResponse Valid() => CrashReportParityTests.Read(14, CrashReportParityTests.Fixture("v14.json"));

    private static ParsedCrashReportModel Report() => Valid().Report!;

    private static ParsedCrashReportModuleModel Module() => Report().Modules[0];

    private static CrashReportParseResponse WithModule(ParsedCrashReportModuleModel module) =>
        CrashReportParseResponse.Parsed(Report() with { Modules = new[] { module } });

    private static CrashReportParseOutcome ToEntity(CrashReportParseResponse response, byte version = 14) =>
        CrashReportParseResults.ToEntity(NullLogger.Instance, response, TenantId.Bannerlord, FileId, Url, Instant.FromUtc(2026, 12, 1, 0, 0), version, out _);

    [Theory]
    [InlineData((byte) 12, "v12.html")]
    [InlineData((byte) 13, "v13.json")]
    [InlineData((byte) 14, "v14.json")]
    public void Response_RoundTripsOverTheWire_ToTheSameEntities(byte version, string fixture)
    {
        var response = CrashReportParityTests.Read(version, CrashReportParityTests.Fixture(fixture));

        // Written as the service writes it, read as the server reads it.
        var json = Encoding.UTF8.GetString(ParsingJsonContext.SerializeCrashReportAnswer(response).ToArray());
        var read = JsonSerializer.Deserialize(json, ParsingJsonContext.Default.CrashReportParseResponse)!;

        Assert.Contains("\"status\":\"Parsed\"", json);
        Assert.Contains("\"manifestUtf8\":\"", json);
        Assert.Equal(json, Encoding.UTF8.GetString(ParsingJsonContext.SerializeCrashReportAnswer(read).ToArray()));
        CrashReportParseResults.ToEntity(NullLogger.Instance, response, TenantId.Bannerlord, FileId, Url, Instant.FromUtc(2026, 12, 1, 0, 0), version, out var direct);
        CrashReportParseResults.ToEntity(NullLogger.Instance, read, TenantId.Bannerlord, FileId, Url, Instant.FromUtc(2026, 12, 1, 0, 0), version, out var overTheWire);
        Assert.Equal(CrashReportEntitySnapshot.Describe(direct), CrashReportEntitySnapshot.Describe(overTheWire));
        Assert.NotEqual("<none>", CrashReportEntitySnapshot.Describe(direct));
    }

    // Long texts are written in segments; a surrogate pair, quotes and control characters at any boundary survive.
    [Theory]
    [InlineData(16 * 1024 - 1)]
    [InlineData(16 * 1024)]
    [InlineData(16 * 1024 + 1)]
    public void LongTexts_RoundTripExactly(int emojiAt)
    {
        var text = new StringBuilder(new string('x', 3 * 16 * 1024)) { [10] = '"', [16 * 1024] = '\\', [16 * 1024 + 7] = '\n', [20000] = '<' };
        text.Remove(emojiAt, 2).Insert(emojiAt, "🎮");
        var report = Report() with { ExceptionText = text.ToString(), Metadata = Report().Metadata with { Runtime = "ünïcödé & <b>" } };

        var json = ParsingJsonContext.SerializeCrashReportAnswer(CrashReportParseResponse.Parsed(report));
        var read = JsonSerializer.Deserialize(json.ToArray(), ParsingJsonContext.Default.CrashReportParseResponse)!;

        Assert.Equal(report.ExceptionText, read.Report!.ExceptionText);
        Assert.Equal("ünïcödé & <b>", read.Report.Metadata.Runtime);
        Assert.Equal(report.Modules[0].ManifestUtf8, read.Report.Modules[0].ManifestUtf8);
    }

    [Fact]
    public void FailedAndUnhandled_RoundTrip()
    {
        foreach (var response in new[] { CrashReportParseResponse.Failed("bad"), CrashReportParseResponse.UnhandledVersion() })
        {
            var json = JsonSerializer.Serialize(response, ParsingJsonContext.Default.CrashReportParseResponse);
            Assert.Equal(response.Status, JsonSerializer.Deserialize(json, ParsingJsonContext.Default.CrashReportParseResponse)!.Status);
        }
    }

    [Fact]
    public void ValidAnswer_IsAccepted()
    {
        Assert.Null(CrashReportParseResults.Validate(Valid(), 14));
        Assert.Equal(CrashReportParseOutcome.Parsed, ToEntity(Valid()));
    }

    public static IEnumerable<object[]> HostileAnswers()
    {
        var text = new string('t', CrashReportParseResults.MaxTextLength + 1);
        var report = Report();
        var module = Module();
        var deep = string.Concat(Enumerable.Repeat("{\"a\":", 70)) + "1" + new string('}', 70);

        yield return new object[] { "unknown status", Valid() with { Status = (CrashReportParseStatus) 42 } };
        yield return new object[] { "parsed without report", Valid() with { Report = null } };
        yield return new object[] { "failed without details", new CrashReportParseResponse { Status = CrashReportParseStatus.Failed } };
        yield return new object[] { "no metadata", CrashReportParseResponse.Parsed(report with { Metadata = null! }) };
        yield return new object[] { "no exception list", CrashReportParseResponse.Parsed(report with { Exceptions = null! }) };
        yield return new object[] { "too many exceptions", CrashReportParseResponse.Parsed(report with { Exceptions = Enumerable.Repeat(report.Exceptions[0], CrashReportParseResults.MaxExceptions + 1).ToArray() }) };
        yield return new object[] { "empty exception", CrashReportParseResponse.Parsed(report with { Exceptions = new ParsedCrashReportExceptionModel[] { null! } }) };
        yield return new object[] { "no module list", CrashReportParseResponse.Parsed(report with { Modules = null! }) };
        yield return new object[] { "too many modules", CrashReportParseResponse.Parsed(report with { Modules = Enumerable.Repeat(module, CrashReportParseResults.MaxModules + 1).ToArray() }) };
        yield return new object[] { "no exception text", CrashReportParseResponse.Parsed(report with { ExceptionText = null! }) };
        yield return new object[] { "overlong exception text", CrashReportParseResponse.Parsed(report with { ExceptionText = new string('e', CrashReportParseResults.MaxExceptionTextLength + 1) }) };
        yield return new object[] { "NUL in exception text", CrashReportParseResponse.Parsed(report with { ExceptionText = "a\0b" }) };
        yield return new object[] { "NUL in metadata", CrashReportParseResponse.Parsed(report with { Metadata = report.Metadata with { GameName = "Banner\0lord" } }) };
        yield return new object[] { "overlong metadata", CrashReportParseResponse.Parsed(report with { Metadata = report.Metadata with { Runtime = text } }) };
        yield return new object[] { "NUL in exception type", CrashReportParseResponse.Parsed(report with { Exceptions = new[] { report.Exceptions[0] with { Type = "Sys\0tem" } } }) };
        yield return new object[] { "empty module", WithModule(null!) };
        yield return new object[] { "NUL in module name", WithModule(module with { Name = "Har\0mony" }) };
        yield return new object[] { "overlong module url", WithModule(module with { Url = text }) };
        yield return new object[] { "NUL in update info", WithModule(module with { UpdateInfo = new ParsedCrashReportUpdateInfoModel { Provider = "Nexus\0Mods", Value = "1" } }) };
        yield return new object[] { "no module metadata list", WithModule(module with { AdditionalMetadata = null! }) };
        yield return new object[] { "too many module metadata entries", WithModule(module with { AdditionalMetadata = Enumerable.Repeat(new ParsedCrashReportMetadataEntryModel { Key = "k", Value = "v" }, CrashReportParseResults.MaxMetadataEntries + 1).ToArray() }) };
        yield return new object[] { "empty module metadata entry", WithModule(module with { AdditionalMetadata = new ParsedCrashReportMetadataEntryModel[] { null! } }) };
        yield return new object[] { "NUL in module metadata", WithModule(module with { AdditionalMetadata = new[] { new ParsedCrashReportMetadataEntryModel { Key = "k\0", Value = "v" } } }) };
        yield return new object[] { "negative involved index", WithModule(module with { InvolvedIndex = -1 }) };
        yield return new object[] { "no manifest", WithModule(module with { ManifestUtf8 = null! }) };
        yield return new object[] { "manifest not JSON", WithModule(module with { ManifestUtf8 = Encoding.UTF8.GetBytes("{not json") }) };
        yield return new object[] { "manifest not an object", WithModule(module with { ManifestUtf8 = Encoding.UTF8.GetBytes("[1,2]") }) };
        yield return new object[] { "manifest too deep", WithModule(module with { ManifestUtf8 = Encoding.UTF8.GetBytes(deep) }) };
        yield return new object[] { "manifest with NUL escape", WithModule(module with { ManifestUtf8 = Encoding.UTF8.GetBytes("{\"Name\":\"a\\u0000b\"}") }) };
        yield return new object[] { "overlong manifest", WithModule(module with { ManifestUtf8 = Encoding.UTF8.GetBytes("{\"a\":\"" + new string('m', CrashReportParseResults.MaxManifestLength) + "\"}") }) };
    }

    [Theory]
    [MemberData(nameof(HostileAnswers))]
    public void HostileAnswer_IsRejected_AsTheReportsParseFailure(string name, CrashReportParseResponse response)
    {
        Assert.False(CrashReportParseResults.Validate(response, 14) is null, name);
        Assert.Equal(CrashReportParseOutcome.ParseFailed, ToEntity(response));
    }

    [Fact]
    public void ManifestWithEscapedBackslash_IsNotANul()
    {
        var response = WithModule(Module() with { ManifestUtf8 = Encoding.UTF8.GetBytes("{\"Name\":\"a\\\\u0000b\"}") });

        Assert.Null(CrashReportParseResults.Validate(response, 14));
    }

    [Theory]
    [InlineData((byte) 15, "UnhandledVersion")]
    [InlineData((byte) 14, "ParseFailed")]
    [InlineData((byte) 0, "ParseFailed")]
    public void UnhandledVersionAnswer_IsBelievedOnlyForUnhandledVersions(byte version, string expected)
    {
        Assert.Equal(expected, ToEntity(CrashReportParseResponse.UnhandledVersion(), version).ToString());
    }

    [Fact]
    public void ParsedAnswer_ForAnUnhandledVersion_IsRejected()
    {
        Assert.Equal(CrashReportParseOutcome.ParseFailed, ToEntity(Valid(), 15));
    }

    [Fact]
    public void ModuleIds_AreCheckedByTheDomainPrimitives()
    {
        Assert.Equal(CrashReportParseOutcome.ParseFailed, ToEntity(WithModule(Module() with { Id = new string('m', ModuleId.MaxLength + 1) })));
        Assert.Equal(CrashReportParseOutcome.ParseFailed, ToEntity(WithModule(Module() with { Id = null })));
    }

    // Deeper than the contract's 128 levels or over the answer limit: not trusted to be an answer at all.
    [Fact]
    public async Task DeepOrHugeWireAnswer_IsInvalidData()
    {
        var deep = "{\"status\":\"Parsed\",\"x\":" + new string('[', 200) + new string(']', 200) + "}";
        var huge = new StringContent("{}", Encoding.UTF8, "application/json");
        huge.Headers.ContentLength = ParsingHttpClient.MaxResponseSize + 1L;

        foreach (var content in new HttpContent[] { new StringContent(deep, Encoding.UTF8, "application/json"), huge })
        {
            var client = new ParsingHttpClient(new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = content }))
            {
                BaseAddress = new Uri("http://parsing.test/"),
            }, new ParsingGate(4));

            await Assert.ThrowsAsync<InvalidDataException>(() => client.ParseCrashReportAsync(14, Encoding.UTF8.GetBytes("{}"), CrashReportParseOrigin.Ingest, CancellationToken.None));
        }
    }
}
