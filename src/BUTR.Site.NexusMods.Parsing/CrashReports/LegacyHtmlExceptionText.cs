using System.Net;
using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Parsing.CrashReports;

/// <summary>
/// Removes the HTML that BUTR.CrashReport's legacy HTML parser leaves in exception text: the call stack's list markup,
/// the closing tags it adds for raw generics such as <c>MbEvent&lt;T&gt;</c> (which it reads as elements), the empty
/// attribute values it gives multi-argument generics (<c>&lt;hero, int=""&gt;</c>), and character entities. Used on
/// new reports and on stored ones, so both end up in the plain-text format of JSON reports.
/// </summary>
public static partial class LegacyHtmlExceptionText
{
    [GeneratedRegex("""<ol\s*>(\r?\n)?|</?(ol|li|br)\s*/?>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListMarkup();

    // Nothing in a stack trace or exception message writes "</" itself; every one is a tag the parser closed.
    [GeneratedRegex("""</[^<>]*>""", RegexOptions.CultureInvariant)]
    private static partial Regex ClosingTag();

    [GeneratedRegex("""=""(?=[^<>]*>)""", RegexOptions.CultureInvariant)]
    private static partial Regex EmptyAttributeValue();

    public static string Clean(string text)
    {
        if (text.IndexOfAny(['<', '&']) < 0)
            return text;

        var withoutTags = EmptyAttributeValue().Replace(ClosingTag().Replace(ListMarkup().Replace(text, string.Empty), string.Empty), string.Empty);
        return WebUtility.HtmlDecode(withoutTags);
    }
}
