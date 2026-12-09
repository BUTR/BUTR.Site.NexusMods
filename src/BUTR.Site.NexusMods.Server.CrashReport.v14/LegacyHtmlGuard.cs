using HtmlAgilityPack;

using System;
using System.Threading;

namespace BUTR.Site.NexusMods.Server.CrashReport.v14;

/// <summary>Rejects legacy HTML that would overflow the stack or spin inside BUTR.CrashReport's parser.</summary>
internal static class LegacyHtmlGuard
{
    // HtmlAgilityPack's InnerText recurses per level; unclosed generic type names in call stacks nest only until the next </li>.
    public const int MaxNesting = 1024;

    // The parser runs one string.Replace over the region per open tag; 10^10 scanned chars is about a second.
    public const long MaxEscapeWork = 4_000_000_000;

    private const string EnhancedStacktraceStart1 = "<div id='enhanced-stacktrace' class='headers-container'>";
    private const string EnhancedStacktraceStart2 = "<div id=\"enhanced-stacktrace\" class=\"headers-container\">";
    private const string DivEnd = "</div>";

    public static string? Check(string content, CancellationToken ct) => Check(content, ct, out _);

    /// <summary>Also hands out the document it built, when the content passed.</summary>
    public static string? Check(string content, CancellationToken ct, out HtmlDocument? document)
    {
        document = null;

        // Same substitution as the parser.
        content = content.Replace("<filename unknown>", "NULL");

        var loaded = new HtmlDocument { OptionMaxNestedChildNodes = MaxNesting };
        try
        {
            loaded.LoadHtml(content);
        }
        catch (Exception e)
        {
            return e.Message;
        }

        ct.ThrowIfCancellationRequested();
        var work = EscapeWork(content, ct);
        if (work > MaxEscapeWork)
            return $"Escaping the enhanced stacktrace would scan {work} characters, over the {MaxEscapeWork} limit.";

        document = loaded;
        return null;
    }

    // Mirrors the region and tag selection of CrashReportParser.GetEnhancedStacktrace.
    internal static long EscapeWork(string content, CancellationToken ct = default)
    {
        var span = content.AsSpan();
        var start = -1;
        if (span.IndexOf(EnhancedStacktraceStart1, StringComparison.Ordinal) is var start1 and not -1) start = start1;
        if (span.IndexOf(EnhancedStacktraceStart2, StringComparison.Ordinal) is var start2 and not -1) start = start2;

        // Since 14.0.0.112 a report without the block escapes nothing.
        if (start == -1)
            return 0;

        var length = span[start..].IndexOf(DivEnd, StringComparison.Ordinal) - DivEnd.Length;
        if (length <= 0)
            return 0;

        var region = span.Slice(start, length);
        long tags = 0;
        var scanned = 0;
        while (region.IndexOf('<') is var open and not -1 && region[open..].IndexOf('>') is var close and not -1)
        {
            var tag = region.Slice(open, close + 1);
            region = region[(open + close + 1)..];
            if ((++scanned & 0xFFF) == 0)
                ct.ThrowIfCancellationRequested();
            if (tag.Length < 2 || tag[1] == '/' || tag[^2] == '/') continue;
            if (tag is "<ul>" or "<li>" or "<br>" or "<pre>" || tag.SequenceEqual(EnhancedStacktraceStart1) || tag.SequenceEqual(EnhancedStacktraceStart2)) continue;
            tags++;
        }
        return tags * length;
    }
}
