using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;

public sealed record CompatibilityScoreRequestModuleEntry
{
    public required ModuleId ModuleId { get; init; }
    public ModuleVersion ModuleVersion { get; init; } = ModuleVersion.From(string.Empty);
}