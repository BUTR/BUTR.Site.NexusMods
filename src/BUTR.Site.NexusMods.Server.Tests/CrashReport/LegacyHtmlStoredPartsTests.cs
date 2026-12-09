using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Server.CrashReport.v14;

using System.Buffers;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// Legacy HTML reports are parsed up to their assemblies only: what comes after is never stored. Against the whole
// report, the stored answer must not change.
public sealed class LegacyHtmlStoredPartsTests
{
    // The fixture laid out as real reports are: the stored sections first, then assemblies, Harmony patches, log files
    // and the mini-dump, with the markup real reports use for them.
    private static string RealLayout()
    {
        // Real reports list a module's additional assemblies with their full name, which the assembly parser reads.
        var fixture = CrashReportParityTests.Fixture("v12.html").Replace("\r\n", "\n", StringComparison.Ordinal).Replace("0Harmony.dll<br>", "0Harmony.dll (0Harmony, Version=2.2.2.0, Culture=neutral, PublicKeyToken=null)<br>", StringComparison.Ordinal);
        var tail = new StringBuilder("<div class='root-container'><h2><a href='javascript:;' class='headers'>+ Assemblies</a></h2><div id='assemblies' class='headers-container'><label>Hide: </label><label><input type='checkbox'> Modules</label><ul>\n");
        for (var i = 0; i < 200; i++)
            tail.Append("<li class='module_assembly'>Mod.Assembly").Append(i).Append(", 1.0.0.0, MSIL, 0123456789abcdef0123456789abcdef, <a href=\"../Modules/Mod/bin/Mod.Assembly").Append(i).Append(".dll\">../Modules/Mod/bin/Mod.Assembly").Append(i).Append(".dll</a></li>\n");
        tail.Append("</ul></div></div><div class='root-container'><h2><a href='javascript:;' class='headers'>+ Harmony Patches</a></h2><div id='harmony-patches' class='headers-container'><ul>\n");
        for (var i = 0; i < 100; i++)
            tail.Append("<li>\nTaleWorlds.Type").Append(i).Append(".Method\n<ul>\n<li>\nPrefixes\n<ul>\n<li>Owner: mod.").Append(i).Append("; Namespace: Mod.Patches.Prefix").Append(i).Append("; </li>\n</ul>\n</li>\n</ul>\n</li>\n<br/>\n");
        tail.Append("</ul></div></div><div class='root-container'><h2><a href='javascript:;' class='headers'>+ Log Files</a></h2><div id='log-files' class='headers-container'><ul>\n<li><a>default20240222</a></br><ul><ul>");
        for (var i = 0; i < 300; i++)
            tail.Append("<li>[2024-02-22T07:24:34.7323262-05:00] [Mod.Logger] [INF]: Log line ").Append(i).Append(" &lt;b&gt;</li>\n");
        tail.Append("</ul></ul></li></ul></div></div><div class='root-container' style='display:none;'><h2>+ Mini Dump</h2><div id='mini-dump' class='headers-container'><!-- MINI DUMP --></div></div>");

        var start = fixture.IndexOf("<div id=\"assemblies\">", StringComparison.Ordinal);
        var end = fixture.IndexOf("</body>", StringComparison.Ordinal);
        return fixture[..start] + tail + fixture[end..];
    }

    private static string Answer(string content, bool storedPartsOnly) =>
        Encoding.UTF8.GetString(ParsingJsonContext.SerializeCrashReportAnswer(
            CrashReportV14.ParseLegacyHtml(12, Encoding.UTF8.GetBytes(content), storedPartsOnly, CancellationToken.None)).ToArray());

    [Fact]
    public void RealLayout_IsCutBeforeTheAssemblies_WithTheSameAnswer()
    {
        var report = RealLayout();

        var head = LegacyHtmlStoredParts.Read(report, CancellationToken.None);

        Assert.NotNull(head);
        Assert.True(head!.Length < report.Length / 3, $"{head.Length} of {report.Length}");
        var whole = Answer(report, storedPartsOnly: false);
        Assert.True(whole.Contains("\"status\":\"Parsed\"", StringComparison.Ordinal), whole);
        Assert.Equal(Answer(report, storedPartsOnly: false), Answer(report, storedPartsOnly: true));
    }

    [Theory]
    [InlineData("<game version='v9.9.9' />")]
    [InlineData("<launcherex version='9.9' />")]
    [InlineData("<div id='installed-modules'><ul><li>Id: Late</li></ul></div>")]
    [InlineData("<div id=\"exception\">late</div>")]
    [InlineData("<div id='enhanced-stacktrace' class='headers-container'></div>")]
    public void TailWithSomethingTheParserReads_IsNotCut(string late)
    {
        var report = RealLayout().Replace("</body>", late + "</body>", StringComparison.Ordinal);

        Assert.Null(LegacyHtmlStoredParts.Cut(report));
    }

    [Fact]
    public void UnclosedStoredSection_IsParsedWhole()
    {
        var report = RealLayout().Replace("</ul>\n</div>\n<div id=\"involved-modules\">", "\n<div id=\"involved-modules\">", StringComparison.Ordinal);
        Assert.NotNull(LegacyHtmlStoredParts.Cut(report));

        Assert.Null(LegacyHtmlStoredParts.Read(report, CancellationToken.None));
        Assert.Equal(Answer(report, storedPartsOnly: false), Answer(report, storedPartsOnly: true));
    }

    // Random edits around the tokens the parser and the cut look for. Where the whole report parses, the cut report
    // gives the same answer; where it fails, the cut report may parse, as only unstored sections were dropped.
    [Fact]
    public void RandomEdits_KeepTheStoredAnswer()
    {
        var tokens = new[]
        {
            "<br>", "</br>", "<ul>", "</ul>", "<li>", "</li>", "<div>", "</div>", "<!--", "-->", "<script>", "</script>", "<", ">",
            "<div id='assemblies'>", "<div id=\"harmony-patches\">", "Id: ", "Type: ", "Message: ", "CallStack:", "\n", "x",
        };
        var report = RealLayout();
        var random = new Random(2024);
        var compared = 0;
        for (var i = 0; i < 1500; i++)
        {
            var text = new StringBuilder(report);
            for (var edits = random.Next(1, 5); edits > 0; edits--)
            {
                var at = random.Next(text.Length);
                switch (random.Next(3))
                {
                    case 0: text.Insert(at, tokens[random.Next(tokens.Length)]); break;
                    case 1: text.Remove(at, Math.Min(random.Next(1, 60), text.Length - at)); break;
                    default:
                        var from = random.Next(text.Length);
                        text.Insert(at, text.ToString(from, Math.Min(random.Next(1, 120), text.Length - from)));
                        break;
                }
            }

            var whole = Answer(text.ToString(), storedPartsOnly: false);
            if (!whole.Contains("\"status\":\"Parsed\"", StringComparison.Ordinal))
                continue;
            compared++;
            var cut = Answer(text.ToString(), storedPartsOnly: true);
            Assert.True(whole == cut, $"edit {i}:\n--- whole:\n{whole}\n--- cut:\n{cut}");
        }
        Assert.True(compared > 500, $"{compared} edits parsed");
    }
}
