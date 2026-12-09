namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

internal static class ManifestSizeLimits
{
    /// <summary>XML and JSON manifests: a few KB in practice.</summary>
    public const long Text = 1L * 1024 * 1024;

    /// <summary>Plugin assemblies, read whole into memory for their metadata.</summary>
    public const long Assembly = 64L * 1024 * 1024;
}
