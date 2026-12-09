namespace BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;

public sealed record CompatibilityScoreModel
{
    public required ICollection<CompatibilityScoreResultModuleEntry> Modules { get; init; }
}