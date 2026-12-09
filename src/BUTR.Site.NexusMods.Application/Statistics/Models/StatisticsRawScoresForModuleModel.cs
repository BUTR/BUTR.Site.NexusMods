using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record StatisticsRawScoresForModuleModel
{
    public required ModuleId ModuleId { get; init; }
    public required RawScoreForModuleVersionModel[] RawScores { get; init; }
}