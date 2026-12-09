namespace BUTR.Site.NexusMods.Server.Utils.Kebab;

internal static class KebabUtils
{
    public static string ToKebab(string s) => string.IsNullOrEmpty(s) ? s : CaseConverter.Converters.ToKebabCase(s);
}