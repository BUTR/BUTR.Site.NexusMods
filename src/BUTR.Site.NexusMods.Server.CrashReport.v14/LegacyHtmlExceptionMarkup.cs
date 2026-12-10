using System;
using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Server.CrashReport.v14;

/// <summary>
/// Older legacy HTML reports write generics raw (<c>MbEvent&lt;T&gt;.InvokeList</c>), so the HTML parser reads them as
/// elements: lowercased, with closing tags added and multi-argument lists turned into attributes. Escaping every
/// <c>&lt;</c> in the exception section that does not start the section's own markup keeps them as text.
/// </summary>
internal static partial class LegacyHtmlExceptionMarkup
{
    [GeneratedRegex("""<div\s+id\s*=\s*['"]exception['"][^>]*>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExceptionSection();

    // The section's markup: line breaks and the call stack list.
    [GeneratedRegex("""<(?!/?\s*(br|ol|li)\b)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TextLessThan();

    public static string EscapeGenerics(string content)
    {
        var section = ExceptionSection().Match(content);
        if (!section.Success)
            return content;

        var start = section.Index + section.Length;
        var end = content.IndexOf("</div>", start, StringComparison.OrdinalIgnoreCase);
        if (end < 0)
            return content;

        return string.Concat(content.AsSpan(0, start), TextLessThan().Replace(content[start..end], "&lt;"), content.AsSpan(end));
    }
}
