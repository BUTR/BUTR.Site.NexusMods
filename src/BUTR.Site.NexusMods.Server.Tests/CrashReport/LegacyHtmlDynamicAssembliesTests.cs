using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Server.CrashReport.v14;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

public sealed class LegacyHtmlDynamicAssembliesTests
{
    [Theory]
    [InlineData("<li class=' dynamic_assembly'>Microsoft.GeneratedCode, 1.0.0.0, None, </li>")]
    [InlineData("<li class=\"dynamic_assembly\">Anonymously Hosted DynamicMethods Assembly, 0.0.0.0, Unknown,\n</li>")]
    public void DynamicAssemblyWithoutHash_Parses(string entry)
    {
        // Real reports script the enhanced stacktrace after the assemblies, so they are parsed whole.
        var report = CrashReportParityTests.Fixture("v12.html")
            .Replace("0Harmony.dll<br>", "0Harmony.dll (0Harmony, Version=2.2.2.0, Culture=neutral, PublicKeyToken=null)<br>", StringComparison.Ordinal)
            .Replace("<div id=\"assemblies\">\n<ul></ul>", "<div id=\"assemblies\">\n<ul>" + entry + "</ul>", StringComparison.Ordinal)
            .Replace("<div id=\"assemblies\">\r\n<ul></ul>", "<div id=\"assemblies\">\r\n<ul>" + entry + "</ul>", StringComparison.Ordinal)
            .Replace("</body>", "<script>document.getElementById(\"enhanced-stacktrace\");</script></body>", StringComparison.Ordinal);
        Assert.Contains(entry, report, StringComparison.Ordinal);
        Assert.Null(LegacyHtmlStoredParts.Cut(report));

        var response = CrashReportParityTests.Read(12, report);

        Assert.True(response.Status == CrashReportParseStatus.Parsed, $"{response.Failure?.Type}: {response.Failure?.Message}");
    }
}
