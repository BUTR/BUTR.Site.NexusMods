using Microsoft.Extensions.Logging;

using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Application.GitHub;

public static partial class CrashReportFingerprintReferenceParser
{
    internal const int MatchTimeoutMilliseconds = 1000;

    // A whole-word closing keyword (fix/close/resolve, any tense) not directly negated, + "fp:" + a whole Crockford
    // base32 token of a 64-bit hash (13 chars). Case-insensitive; the alphabet excludes I/L/O/U.
    [GeneratedRegex(@"(?<!(?:\bnot|n['’]t|\bnever|\bcannot)\s+)\b(?:fix(?:e[sd])?|close[sd]?|resolve[sd]?)\s+fp:([0-9A-HJKMNP-TV-Z]{13})(?![0-9A-Z_])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
    private static partial Regex ReferenceRegex();

    /// <summary>Fingerprints the text closes; none when matching runs past the timeout.</summary>
    public static IReadOnlyList<string> Parse(string? text, ILogger? logger = null) => Parse(text, ReferenceRegex(), logger);

    internal static IReadOnlyList<string> Parse(string? text, Regex regex, ILogger? logger)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var seen = new HashSet<string>();
        var result = new List<string>();
        try
        {
            foreach (Match match in regex.Matches(text))
            {
                var fingerprint = match.Groups[1].Value.ToUpperInvariant();
                if (seen.Add(fingerprint))
                    result.Add(fingerprint);
            }
        }
        catch (RegexMatchTimeoutException e)
        {
            logger?.LogWarning(e, "Looking for crash report fingerprints in {Length} characters timed out; treated as none", text.Length);
            return [];
        }
        return result;
    }
}
