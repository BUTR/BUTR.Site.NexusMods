using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record StatisticsInvolvedModuleScoresForGameVersionModel
{
    public required GameVersion GameVersion { get; init; }
    public required ModuleStorageModel[] Modules { get; init; }
}