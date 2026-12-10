using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record RawScoreForModuleVersionModel
{
    public required ModuleVersion ModuleVersion { get; init; }
    public required double RawScore { get; init; }
    public required int TotalCount { get; init; }
}