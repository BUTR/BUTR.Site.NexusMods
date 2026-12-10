using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;

using System.Buffers;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class CrashReportReaderTests
{
    [Theory]
    [InlineData((byte) 12, "v12.html")]
    [InlineData((byte) 13, "v13.json")]
    [InlineData((byte) 14, "v14.json")]
    public void Cancelled_IsThrown_NotTheReportsFailure(byte version, string fixture)
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            CrashReportReader.Read(CrashReportParser.Parsers, version, Encoding.UTF8.GetBytes(CrashReportParityTests.Fixture(fixture)), cts.Token));
    }

    // A parser that is cancelled part way stops at its next check rather than finishing.
    [Fact]
    public void CancelledDuringParse_IsThrown()
    {
        using var cts = new CancellationTokenSource();
        CrashReportParse cancelling = (_, _, ct) =>
        {
            cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return CrashReportParseResponse.Failed("unreachable");
        };

        Assert.ThrowsAny<OperationCanceledException>(() =>
            CrashReportReader.Read(new CrashReportParsers(cancelling, cancelling, cancelling), 14, Encoding.UTF8.GetBytes("{}"), cts.Token));
    }

    [Fact]
    public void Content_IsNotModified()
    {
        var content = Encoding.UTF8.GetBytes(CrashReportParityTests.Fixture("v14.json").Replace("Prefab", "Pre\0fab"));
        var copy = content.ToArray();

        CrashReportReader.Read(CrashReportParser.Parsers, 14, content, CancellationToken.None);

        Assert.Equal(copy, content);
    }

    // Invalid UTF-8 reads as it did when the report was decoded to text first.
    [Fact]
    public void InvalidUtf8_ParsesAsDecodedText()
    {
        var text = CrashReportParityTests.Fixture("v14.json");
        var at = text.IndexOf("Prefab", StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(text).ToList();
        bytes.Insert(Encoding.UTF8.GetByteCount(text[..at]), 0xFF);
        var decoded = Encoding.UTF8.GetString(bytes.ToArray());

        var fromBytes = CrashReportReader.Read(CrashReportParser.Parsers, 14, bytes.ToArray(), CancellationToken.None);
        var fromText = CrashReportParityTests.Read(14, decoded);

        Assert.Equal(CrashReportParseStatus.Parsed, fromBytes.Status);
        Assert.Equal(Encoding.UTF8.GetString(ParsingJsonContext.SerializeCrashReportAnswer(fromText).ToArray()),
            Encoding.UTF8.GetString(ParsingJsonContext.SerializeCrashReportAnswer(fromBytes).ToArray()));
    }

    [Fact]
    public void TextParts_JoinsLikeAStringBuilder()
    {
        string? none = null;
        var parts = new TextParts();
        var builder = new StringBuilder();
        foreach (var (a, b) in new[] { ("first", "x"), (none, "y"), ("ünï", none) })
        {
            parts.Append($"""

{a}Line
{b}

""");
            builder.Append($"""

{a}Line
{b}

""");
        }

        Assert.Equal(builder.ToString(), parts.ToString());
    }
}
