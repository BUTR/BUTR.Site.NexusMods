using BUTR.Site.NexusMods.Application.GitHub;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests.GitHub;

public sealed class CrashReportFingerprintReferenceParserTests
{
    [Fact]
    public void Parse_SingleFixesReference()
    {
        Assert.Equal(new[] { "8M4SFHDNM7GXR" }, CrashReportFingerprintReferenceParser.Parse("Fixes fp:8M4SFHDNM7GXR"));
    }

    [Theory]
    [InlineData("fixes fp:8M4SFHDNM7GXR")]
    [InlineData("Fixed fp:8M4SFHDNM7GXR")]
    [InlineData("closes fp:8M4SFHDNM7GXR")]
    [InlineData("Resolved fp:8M4SFHDNM7GXR")]
    public void Parse_AcceptsClosingKeywordsAnyTense(string text)
    {
        Assert.Equal(new[] { "8M4SFHDNM7GXR" }, CrashReportFingerprintReferenceParser.Parse(text));
    }

    [Fact]
    public void Parse_UpperCasesLowerCaseToken()
    {
        Assert.Equal(new[] { "8M4SFHDNM7GXR" }, CrashReportFingerprintReferenceParser.Parse("fixes fp:8m4sfhdnm7gxr"));
    }

    [Fact]
    public void Parse_DedupesRepeatedReferences()
    {
        var body = "Fixes fp:8M4SFHDNM7GXR\nAlso resolves fp:8M4SFHDNM7GXR";
        Assert.Equal(new[] { "8M4SFHDNM7GXR" }, CrashReportFingerprintReferenceParser.Parse(body));
    }

    [Fact]
    public void Parse_MultipleDistinctReferencesInOrder()
    {
        var body = "Fixes fp:8M4SFHDNM7GXR and fixes fp:ABCDEFGH1234K";
        Assert.Equal(new[] { "8M4SFHDNM7GXR", "ABCDEFGH1234K" }, CrashReportFingerprintReferenceParser.Parse(body));
    }

    [Fact]
    public void Parse_BareFingerprintWithoutKeyword_Ignored()
    {
        Assert.Empty(CrashReportFingerprintReferenceParser.Parse("see fp:8M4SFHDNM7GXR for details"));
    }

    [Fact]
    public void Parse_MentionWithoutFpPrefix_Ignored()
    {
        Assert.Empty(CrashReportFingerprintReferenceParser.Parse("Fixes #123"));
    }

    [Theory]
    [InlineData("fix fp:8M4SFHDNM7GXR")]
    [InlineData("Fixes fp:8M4SFHDNM7GXR")]
    [InlineData("fixed fp:8M4SFHDNM7GXR")]
    [InlineData("close fp:8M4SFHDNM7GXR")]
    [InlineData("Closed fp:8M4SFHDNM7GXR")]
    [InlineData("resolve fp:8M4SFHDNM7GXR")]
    [InlineData("resolves fp:8M4SFHDNM7GXR")]
    [InlineData("This fixes fp:8M4SFHDNM7GXR.")]
    [InlineData("(fixes fp:8M4SFHDNM7GXR)")]
    [InlineData("- Fixes fp:8M4SFHDNM7GXR, see thread")]
    [InlineData("Notably fixes fp:8M4SFHDNM7GXR")]
    [InlineData("It now fixes fp:8M4SFHDNM7GXR")]
    public void Parse_AcceptsWholeWordKeyword(string text)
    {
        Assert.Equal(new[] { "8M4SFHDNM7GXR" }, CrashReportFingerprintReferenceParser.Parse(text));
    }

    [Theory]
    [InlineData("prefix fp:8M4SFHDNM7GXR")]
    [InlineData("unfixed fp:8M4SFHDNM7GXR")]
    [InlineData("suffixes fp:8M4SFHDNM7GXR")]
    [InlineData("disclosed fp:8M4SFHDNM7GXR")]
    [InlineData("unresolved fp:8M4SFHDNM7GXR")]
    [InlineData("does not close fp:8M4SFHDNM7GXR")]
    [InlineData("doesn't fix fp:8M4SFHDNM7GXR")]
    [InlineData("doesn’t fix fp:8M4SFHDNM7GXR")]
    [InlineData("won't fix fp:8M4SFHDNM7GXR")]
    [InlineData("never fixed fp:8M4SFHDNM7GXR")]
    [InlineData("cannot resolve fp:8M4SFHDNM7GXR")]
    [InlineData("Not fixes fp:8M4SFHDNM7GXR")]
    [InlineData("fixes fp:8M4SFHDNM7GXRING")]
    [InlineData("fixes fp:8M4SFHDNM7GXRABC")]
    [InlineData("fixes fp:8M4SFHDNM7GX")]
    [InlineData("fixes fp:8M4SFHDNM7GXR_old")]
    [InlineData("fixesfp:8M4SFHDNM7GXR")]
    public void Parse_IgnoresEmbeddedNegatedOrMalformedReferences(string text)
    {
        Assert.Empty(CrashReportFingerprintReferenceParser.Parse(text));
    }

    [Fact]
    public void Parse_NegationOnlyAppliesToItsOwnReference()
    {
        var body = "Does not fix fp:8M4SFHDNM7GXR yet, but fixes fp:ABCDEFGH1234K\nCloses fp:0123456789ABC";
        Assert.Equal(new[] { "ABCDEFGH1234K", "0123456789ABC" }, CrashReportFingerprintReferenceParser.Parse(body));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no references here")]
    public void Parse_ReturnsEmptyWhenNothingMatches(string? text)
    {
        Assert.Empty(CrashReportFingerprintReferenceParser.Parse(text));
    }

    [Fact]
    public void Parse_LongWhitespaceRunsStayFast()
    {
        var body = new string(' ', 65536) + "fixes fp:8M4SFHDNM7GXR" + new string('\t', 65536) + "closes" + new string(' ', 65536);
        Assert.Equal(new[] { "8M4SFHDNM7GXR" }, CrashReportFingerprintReferenceParser.Parse(body));
    }

    [Fact]
    public void Parse_TimedOutMatch_IsTreatedAsNoReferences()
    {
        var catastrophic = new System.Text.RegularExpressions.Regex("^(a+)+$", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(20));
        Assert.Empty(CrashReportFingerprintReferenceParser.Parse(new string('a', 64) + "!", catastrophic, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance));
    }
}