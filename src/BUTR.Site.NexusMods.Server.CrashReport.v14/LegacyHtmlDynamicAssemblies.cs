using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Server.CrashReport.v14;

/// <summary>
/// Some legacy HTML reports list dynamic assemblies with an empty hash and no path (<c>Name, 1.0.0.0, None, </c>).
/// BUTR.CrashReport's parser then reads a path that is not there and throws, so the entry gets the DYNAMIC marker it
/// expects instead.
/// </summary>
internal static partial class LegacyHtmlDynamicAssemblies
{
    [GeneratedRegex("""(<li\s+class\s*=\s*['"]\s*dynamic_assembly\s*['"]\s*>[^<]*?),\s*(</li>)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnhashedEntry();

    public static string MarkUnhashed(string content) => UnhashedEntry().Replace(content, "$1, DYNAMIC$2");
}
