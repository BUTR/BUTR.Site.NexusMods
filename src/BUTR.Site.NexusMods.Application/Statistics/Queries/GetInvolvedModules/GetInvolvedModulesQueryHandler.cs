using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;


namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetInvolvedModules;

internal sealed class GetInvolvedModulesQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetInvolvedModulesQuery, List<StatisticsInvolvedModuleScoresForGameVersionModel>>
{
    public async ValueTask<Result<List<StatisticsInvolvedModuleScoresForGameVersionModel>?>> Handle(GetInvolvedModulesQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var result = await unitOfRead.Query<StatisticsCrashScoreInvolvedEntity>()
            .WhereIf(query.GameVersions is { Length: > 0 }, x => query.GameVersions!.Contains((string) x.GameVersion))
            .WhereIf(query.ModuleIds is { Length: > 0 }, x => query.ModuleIds!.Contains((string) x.ModuleId))
            .WhereIf(query.ModuleVersions is { Length: > 0 }, x => query.ModuleVersions!.Contains((string) x.ModuleVersion))
            .Select(x => new
            {
                x.GameVersion,
                x.ModuleId,
                x.ModuleVersion,
                Score = 1 - x.Score,
                Value = x.RawValue,
                CountStable = x.NotInvolvedCount,
                CountUnstable = x.InvolvedCount,
            })
            .OrderBy(x => x.GameVersion).ThenBy(x => x.ModuleId).ThenBy(x => x.ModuleVersion)
            .GroupBy(x => x.GameVersion)
            .Select(g => new StatisticsInvolvedModuleScoresForGameVersionModel
            {
                GameVersion = g.Key,
                Modules = g.GroupBy(y => y.ModuleId).Select(mg => new ModuleStorageModel
                {
                    ModuleId = mg.Key,
                    Versions = mg.GroupBy(z => z.ModuleVersion).Select(vg => new VersionStorageModel
                    {
                        Version = vg.Key,
                        Scores = vg.Select(s => new VersionScoreModel
                        {
                            Version = vg.Key,
                            Score = s.Score,
                            Value = s.Value,
                            CountStable = s.CountStable,
                            CountUnstable = s.CountUnstable,
                        }).ToArray(),
                    }).ToArray(),
                }).ToArray(),
            }).ToListAsync(ct);
        return result;
    }
}