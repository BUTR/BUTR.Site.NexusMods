namespace BUTR.Site.NexusMods.Domain.Entities.Json;

public sealed record DependentModuleModel
{
    public required string Id { get; init; }
    public required string Type { get; init; }
    public required bool IsOptional { get; init; }
    public required string? Version { get; init; }
    public required ApplicationVersionRangeModel? VersionRange { get; init; }
}