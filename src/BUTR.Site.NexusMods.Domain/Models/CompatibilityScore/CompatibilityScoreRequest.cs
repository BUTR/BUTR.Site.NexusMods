using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;

public sealed record CompatibilityScoreRequest
{
    public required GameVersion GameVersion { get; init; }
    public required ICollection<CompatibilityScoreRequestModuleEntry> Modules { get; init; }
}