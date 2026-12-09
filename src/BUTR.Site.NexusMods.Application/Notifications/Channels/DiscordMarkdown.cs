using System.Text;
using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Application.Notifications.Channels;

/// <summary>
/// Notification text is stored flattened, with module ids, mod names and exception messages from uploads inside it, so
/// all of it is shown literally on Discord: no formatting, masked links, mentions or emoji. Bare URLs stay as they are,
/// so Discord still links them (in full, never masked).
/// </summary>
internal static partial class DiscordMarkdown
{
    [GeneratedRegex(@"https?://[^\s<]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Url();

    private const string AlwaysEscaped = "\\*_~`|[]<@";
    // Markers that only start a heading, quote or list item at the beginning of a line.
    private const string LineStartEscaped = "#>-+";

    public static string Escape(string text)
    {
        var sb = new StringBuilder(text.Length + 16);
        var position = 0;
        foreach (Match url in Url().Matches(text))
        {
            EscapeText(sb, text, position, url.Index);
            sb.Append(url.Value);
            position = url.Index + url.Length;
        }
        EscapeText(sb, text, position, text.Length);
        return sb.ToString();
    }

    private static void EscapeText(StringBuilder sb, string text, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            var c = text[i];
            if (AlwaysEscaped.Contains(c) || (LineStartEscaped.Contains(c) && IsLineStart(text, i)))
                sb.Append('\\');
            sb.Append(c);
        }
    }

    private static bool IsLineStart(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (text[i] == '\n')
                return true;
            if (text[i] is not (' ' or '\t'))
                return false;
        }
        return true;
    }
}
