namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal static class ManifestFilePath
{
    public static ReadOnlySpan<char> GetFileName(string filePathOrName)
    {
        var span = filePathOrName.AsSpan();
        var separatorIndex = span.LastIndexOfAny('/', '\\');
        return separatorIndex >= 0 ? span[(separatorIndex + 1)..] : span;
    }

    public static bool FileNameEquals(string filePathOrName, string fileName) =>
        GetFileName(filePathOrName).Equals(fileName, StringComparison.OrdinalIgnoreCase);

    public static bool FileNameHasExtension(string filePathOrName, string extension) =>
        GetFileName(filePathOrName).EndsWith(extension, StringComparison.OrdinalIgnoreCase);
}