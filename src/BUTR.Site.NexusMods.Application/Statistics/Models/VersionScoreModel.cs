using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record VersionScoreModel
{
    public required ModuleVersion Version { get; init; }
    public required double Score { get; init; }
    public required double Value { get; init; }
    public required int CountStable { get; init; }
    public required int CountUnstable { get; init; }
    public double Count => CountStable + CountUnstable;
}