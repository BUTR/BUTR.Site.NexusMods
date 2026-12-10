using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record VersionStorageModel
{
    public required ModuleVersion Version { get; init; }
    public required VersionScoreModel[] Scores { get; init; }
    public double MeanScore => Scores.Length == 0 ? 0 : 1 - (Scores.Sum(x => x.Value) / (double) Scores.Sum(x => x.Count));
};