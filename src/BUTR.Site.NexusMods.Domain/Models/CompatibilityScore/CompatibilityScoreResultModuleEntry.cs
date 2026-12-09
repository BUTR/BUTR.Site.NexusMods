using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;

public sealed record CompatibilityScoreResultModuleEntry
{
    public required ModuleId ModuleId { get; init; }
    public required double Compatibility { get; init; }

    public required double? RecommendedCompatibility { get; init; }
    public required ModuleVersion? RecommendedModuleVersion { get; init; }
}