namespace BUTR.Site.NexusMods.Domain.Entities.Json;

public sealed record ApplicationVersionRangeModel
{
    public required string? Min { get; init; }
    public required string? Max { get; init; }
}