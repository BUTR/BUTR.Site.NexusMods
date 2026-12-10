using HtmlAgilityPack;

using System;
using System.Text.RegularExpressions;
using System.Threading;

namespace BUTR.Site.NexusMods.Server.CrashReport.v14;

/// <summary>
/// Cuts a legacy HTML report down to the part that is stored. Reports put the header, the exception, the enhanced
/// stacktrace and the involved and installed modules first, then the assemblies, Harmony patches, log files, mini-dump,
/// save file and screenshot: most of the report, and most of the parser's document tree, for nothing that is stored.
/// The cut is taken only where it cannot change what the parser reads from the rest.
/// </summary>
internal static partial class LegacyHtmlStoredParts
{
    [GeneratedRegex("""<div\s+id\s*=\s*['"]assemblies['"]""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AssembliesSection();

    [GeneratedRegex("""<div\s+id\s*=\s*['"]harmony-patches['"][^>]*>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HarmonyPatchesSection();

    // Every element the parser reads besides the dropped sections, and the enhanced stacktrace it finds by text.
    [GeneratedRegex("""<\s*(report|game|launcher|launcherex|runtime|butrloader|blse)\b|\bid\s*=\s*['"]?\s*(exception|involved-modules|installed-modules)\b|enhanced-stacktrace""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReadElsewhere();

    private static readonly string[] StoredSections =
    [
        "descendant::div[@id=\"exception\"]",
        "descendant::div[@id=\"involved-modules\"]",
        "descendant::div[@id=\"involved-modules\"]/ul",
        "descendant::div[@id=\"installed-modules\"]",
        "descendant::div[@id=\"installed-modules\"]/ul",
    ];

    /// <summary>
    /// The report up to its assemblies, when that is all the parser would read from it and it passes
    /// <see cref="LegacyHtmlGuard"/>; null when the whole report has to be parsed.
    /// </summary>
    public static string? Read(string content, CancellationToken ct) =>
        Cut(content) is { } head && LegacyHtmlGuard.Check(head, ct, out var document) is null && IsComplete(document!) ? head : null;

    /// <summary>The report up to its assemblies, or null when the whole report has to be parsed.</summary>
    internal static string? Cut(string content)
    {
        var assemblies = AssembliesSection().Match(content);
        if (!assemblies.Success || ReadElsewhere().IsMatch(content.AsSpan(assemblies.Index)))
            return null;

        return content[..assemblies.Index] + HarmonyPatchesStub(content, assemblies.Index);
    }

    /// <summary>
    /// Whether the stored sections of a cut report ended before the cut. The document is built in one pass, so a section
    /// closed before the cut is closed at the same place in the whole report, and the dropped part could not add to it.
    /// </summary>
    private static bool IsComplete(HtmlDocument head)
    {
        foreach (var section in StoredSections)
        {
            if (head.DocumentNode.SelectSingleNode(section) is { Closed: false })
                return false;
        }
        return true;
    }

    // The parser reads the first list of any Harmony patches section without a null check, so a report fails when no
    // section has one. A stand-in for the dropped section, with a list only if it had one, keeps that outcome whatever
    // the kept part holds.
    private static string HarmonyPatchesStub(string content, int from)
    {
        var found = false;
        for (var section = HarmonyPatchesSection().Match(content, from); section.Success; section = section.NextMatch())
        {
            found = true;
            var start = section.Index + section.Length;
            var end = content.IndexOf("</div>", start, StringComparison.OrdinalIgnoreCase);
            if ((end < 0 ? content.AsSpan(start) : content.AsSpan(start, end - start)).Contains("<ul", StringComparison.OrdinalIgnoreCase))
                return "<div id=\"harmony-patches\"><ul></ul></div>";
        }
        return found ? "<div id=\"harmony-patches\"></div>" : string.Empty;
    }
}
