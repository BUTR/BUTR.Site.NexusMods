using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetInvolvedModules;

public sealed record GetInvolvedModulesQuery(
    string[]? GameVersions,
    string[]? ModuleIds,
    string[]? ModuleVersions) : IAppQuery<List<StatisticsInvolvedModuleScoresForGameVersionModel>>;