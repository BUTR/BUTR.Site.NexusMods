namespace BUTR.Site.NexusMods.WasmTools;

/// <summary>TaleWorlds localization string format: <c>{=id}text</c>.</summary>
public static class LocalizationUtils
{
    public static bool TryParseTranslationString(ReadOnlySpan<char> span, out string id, out string content)
    {
        id = string.Empty;
        content = string.Empty;

        if (span.Length < 3 || span[0] != '{' || span[1] != '=')
            return false;

        var idx = span.IndexOf('}');
        if (idx == -1)
            return false;

        id = new string(span[..(idx + 1)]);
        content = new string(span[(idx + 1)..]);
        return true;
    }
}