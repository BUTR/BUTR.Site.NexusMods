namespace BUTR.Site.NexusMods.Parsing.Contracts;

/// <summary>Which game's manifests a file is searched for; each maps to one parser.</summary>
public enum ManifestFormat
{
    Bannerlord,
    Rimworld,
    BepInEx,
    Terraria,
    StardewValley,
}

/// <summary>Which copy of a Nexus Mods file the links point at; they are read differently.</summary>
public enum NexusModsSource
{
    /// <summary>The repacker's zip: anything else is unreadable rather than parsed in another format.</summary>
    Repacked,

    /// <summary>The file as uploaded: any archive format SharpCompress reads, or no archive at all.</summary>
    Original,
}

/// <summary>What a file's parse has used of its budget so far; a file read from two sources passes it on.</summary>
public sealed record ParseBudgetUsage(int Entries, long Bytes, long ParseTimeMilliseconds)
{
    public static readonly ParseBudgetUsage None = new(0, 0, 0);
}

public sealed record NexusModsParseRequest
{
    public const int MaxUrls = 8;

    public required ManifestFormat Format { get; init; }
    public required NexusModsSource Source { get; init; }

    /// <summary>Signed links to the same object, preferred first; the others stand in for a read that fails part way.</summary>
    public required IReadOnlyList<string> Urls { get; init; }

    public ParseBudgetUsage? BudgetSpent { get; init; }

    public string? Validate()
    {
        if (!Enum.IsDefined(Format)) return "Unknown manifest format.";
        if (!Enum.IsDefined(Source)) return "Unknown source.";
        if (Urls is not { Count: > 0 and <= MaxUrls }) return $"Between 1 and {MaxUrls} URLs are required.";
        return Urls.Any(x => !ModParseRequests.IsHttpsUrl(x)) ? "Every URL must be an absolute https URL." : null;
    }
}

/// <summary>
/// One Workshop item's depot manifest. The request code expires minutes after it is issued and only the manifest
/// download needs it; chunks are fetched with the depot key alone.
/// </summary>
public sealed record SteamWorkshopParseRequest
{
    public const int MaxServers = 16;
    public const int DepotKeyLength = 32;

    public required ManifestFormat Format { get; init; }
    public required uint DepotId { get; init; }
    public required ulong ManifestId { get; init; }
    public required ulong ManifestRequestCode { get; init; }
    public required byte[] DepotKey { get; init; }

    /// <summary>Content server base URLs, e.g. <c>https://cache1.steamcontent.com/</c>, preferred first.</summary>
    public required IReadOnlyList<string> Servers { get; init; }

    public string? Validate()
    {
        if (!Enum.IsDefined(Format)) return "Unknown manifest format.";
        if (DepotId == 0 || ManifestId == 0 || ManifestRequestCode == 0) return "Depot id, manifest id and manifest request code are required.";
        if (DepotKey is not { Length: DepotKeyLength }) return $"The depot key must be {DepotKeyLength} bytes.";
        if (Servers is not { Count: > 0 and <= MaxServers }) return $"Between 1 and {MaxServers} content servers are required.";
        return Servers.Any(x => !ModParseRequests.IsHttpsUrl(x)) ? "Every content server must be an absolute https URL." : null;
    }
}

internal static class ModParseRequests
{
    private const int MaxUrlLength = 8192;

    public static bool IsHttpsUrl(string? value) =>
        value is { Length: > 0 and <= MaxUrlLength } &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        string.IsNullOrEmpty(uri.UserInfo);
}
