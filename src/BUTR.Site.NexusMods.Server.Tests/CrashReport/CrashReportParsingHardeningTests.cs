using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Server.CrashReport.v13;
using BUTR.Site.NexusMods.Server.CrashReport.v14;

using Microsoft.Extensions.Logging.Abstractions;

using NodaTime;

using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// Chain lengths stay small enough that even a recursive walk would not overflow the test host.
public sealed class CrashReportParsingHardeningTests
{
    private static readonly CrashReportFileId FileId = CrashReportFileId.From("HARDEN01");
    private static readonly CrashReportUrl Url = CrashReportUrl.From("https://crash.example/HARDEN01");

    private static string LegacyHtml(string exceptionBody, string beforeReport = "") => $"""
        <html><body>{beforeReport}<report version='12'><game version='e1.0.0'/></report>
        <div id="exception">{exceptionBody}</div>
        <div id="installed-modules"><ul></ul></div>
        <div id="involved-modules"><ul></ul></div>
        <div id="assemblies"><ul></ul></div>
        <div id="harmony-patches"><ul></ul></div>
        </body></html>
        """;

    private static string Chain(int innerCount)
    {
        var sb = new StringBuilder("Exception information<br>Type: System.OuterException<br>Message: outer<br>CallStack:<br>");
        for (var i = 0; i < innerCount; i++)
            sb.Append($"Inner Exception information<br>Type: System.Inner{i}Exception<br>Message: m{i}<br>CallStack:<br>");
        return sb.ToString();
    }

    private static bool Parse(byte version, string content, out CrashReportEntity? entity) =>
        CrashReportParseResults.ToEntity(NullLogger.Instance, CrashReportParityTests.Read(version, content),
            TenantId.Bannerlord, FileId, Url, Instant.FromUtc(2026, 12, 1, 0, 0), version, out entity) == CrashReportParseOutcome.Parsed;

    private static bool FromHtml(string html, out CrashReportEntity? entity) => Parse(12, html, out entity);

    [Fact]
    public void LegacyHtml_ChainAtTheCap_IsParsed()
    {
        Assert.True(FromHtml(LegacyHtml(Chain(CrashReportV14.MaxExceptionChainLength - 1)), out var entity));
        Assert.Equal(CrashReportV14.MaxExceptionChainLength, entity!.Exceptions.Count);
    }

    [Fact]
    public void LegacyHtml_ChainOverTheCap_IsAParseFailure()
    {
        Assert.False(FromHtml(LegacyHtml(Chain(200)), out var entity));
        Assert.Null(entity);
    }

    // Over the nesting cap but well under what would overflow HtmlAgilityPack's recursive InnerText here.
    [Fact]
    public void LegacyHtml_DeeplyNestedTags_AreRejectedBeforeParsing()
    {
        var html = LegacyHtml(Chain(0)).Replace("<div id=\"installed-modules\"><ul></ul></div>",
            "<div id=\"installed-modules\"><ul><li>" + string.Concat(Enumerable.Repeat("<b>", 2000)) + "Id: X" + "</li></ul></div>");

        Assert.False(FromHtml(html, out _));
    }

    [Fact]
    public void LegacyHtml_UnclosedTagsInsideListItems_DoNotCountAsDeepNesting()
    {
        // Generic type names in call stacks render as unclosed tags; each </li> closes them again.
        var frames = string.Concat(Enumerable.Range(0, 2000).Select(i => $"<li>at Mod.Type{i}.Run(List<String> x)</li>\n"));
        var html = LegacyHtml($"Exception information<br>Type: System.Exception<br>Message: m<br>CallStack:<br><ol>\n{frames}</ol>");

        Assert.True(FromHtml(html, out _));
    }

    [Fact]
    public void LegacyHtml_ManyTagsInTheEscapedRegion_AreRejected()
    {
        // The parser escapes every open tag of the enhanced stacktrace block, one Replace over the whole block each.
        var block = "<div id='enhanced-stacktrace' class='headers-container'>" + string.Concat(Enumerable.Repeat("<x></x>", 100_000)) + "</div>";
        var html = LegacyHtml(Chain(0), beforeReport: block);

        var stopwatch = Stopwatch.StartNew();
        Assert.False(FromHtml(html, out _));
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), stopwatch.Elapsed.ToString());
    }

    [Fact]
    public void LegacyHtml_ManyTagsWithoutTheBlock_AreParsed()
    {
        // Since 14.0.0.112 a report without the block escapes nothing, so its tags cost no escaping.
        var html = LegacyHtml(Chain(0) + string.Concat(Enumerable.Repeat("<x></x>", 100_000)));

        var stopwatch = Stopwatch.StartNew();
        Assert.True(FromHtml(html, out _));
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), stopwatch.Elapsed.ToString());
    }

    [Fact]
    public void LegacyHtml_ExceptionText_KeepsItsFormat()
    {
        var html = LegacyHtml("Exception information<br>Type: A<br>Message: a<br>CallStack:<br>sa<br>Inner Exception information<br>Type: B<br>Message: b<br>CallStack:<br>sb<br>");

        Assert.True(FromHtml(html, out var entity));
        var expected = "\nException information\nType: A\nMessage: a\nCallStack:\nsa\n\n\nInner Exception information\nType: B\nMessage: b\nCallStack:\nsb\n\n";
        Assert.Equal(expected, entity!.Exception.Replace("\r\n", "\n"));
    }

    private static string JsonReport(int version, int innerCount)
    {
        var exception = "null";
        for (var i = innerCount; i >= 0; i--)
            exception = $$"""{"type":"E{{i}}","message":"m","callStack":"s","innerException":{{exception}},"additionalMetadata":[]}""";
        return $$"""
            {"id":"0190a1b2-0000-7000-8000-000000000001","version":{{version}},"exception":{{exception}},
             "metadata":{"gameName":"Bannerlord","gameVersion":"e1.2.3","additionalMetadata":[]},
             "modules":[],"involvedModules":[],"enhancedStacktrace":[],"assemblies":[],"harmonyPatches":[],"additionalMetadata":[]}
            """;
    }

    [Theory]
    [InlineData(13)]
    [InlineData(14)]
    public void Json_ShortChain_IsParsedWithEveryException(int version)
    {
        var ok = Parse((byte) version, JsonReport(version, 20), out var entity);

        Assert.True(ok);
        Assert.Equal(21, entity!.Exceptions.Count);
        Assert.Equal(20, CountOf(entity.Exception, "Inner Exception information"));
    }

    [Theory]
    [InlineData(13)]
    [InlineData(14)]
    public void Json_ChainDeeperThanTheReaderAllows_IsAParseFailure(int version)
    {
        var ok = Parse((byte) version, JsonReport(version, 200), out var entity);

        Assert.False(ok);
        Assert.Null(entity);
    }

    // The JSON reader stops a deep chain first, so the model-level cap is checked on a model built directly.
    [Theory]
    [InlineData(typeof(CrashReportV13))]
    [InlineData(typeof(CrashReportV14))]
    public void ChainLength_StopsCountingPastTheCap(Type parser)
    {
        var length = parser.GetMethod("ExceptionChainLength", BindingFlags.NonPublic | BindingFlags.Static)!;
        var max = (int) parser.GetField("MaxExceptionChainLength")!.GetValue(null)!;

        Assert.Equal(max, (int) length.Invoke(null, new[] { ModelChain(length, max) })!);
        Assert.Equal(max + 1, (int) length.Invoke(null, new[] { ModelChain(length, 500) })!);
    }

    [Theory]
    [InlineData(typeof(CrashReportV13))]
    [InlineData(typeof(CrashReportV14))]
    public void ExceptionText_IsBuiltWithoutRecursion(Type parser)
    {
        var getException = parser.GetMethod("GetException", BindingFlags.NonPublic | BindingFlags.Static)!;

        var text = (string) getException.Invoke(null, new[] { ModelChain(getException, 500) })!;

        Assert.Equal(499, CountOf(text, "Inner Exception information"));
        Assert.StartsWith("Exception information", text.TrimStart());
    }

    // ILRepack merges two copies of the model; the parser's own methods name the one they use.
    private static object ModelChain(MethodInfo consumer, int length)
    {
        var type = consumer.GetParameters()[0].ParameterType;
        object? inner = null;
        for (var i = 0; i < length; i++)
        {
            var exception = Activator.CreateInstance(type)!;
            type.GetMethod("set_Type")!.Invoke(exception, new object[] { $"E{i}" });
            type.GetMethod("set_InnerException")!.Invoke(exception, new[] { inner });
            inner = exception;
        }
        return inner!;
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var at = text.IndexOf(value, StringComparison.Ordinal); at != -1; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
            count++;
        return count;
    }
}
