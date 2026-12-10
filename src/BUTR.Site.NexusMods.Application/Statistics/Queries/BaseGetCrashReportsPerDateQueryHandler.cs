using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries;

public interface IStatisticsCrashReportsPerDateQuery
{
    LocalDate From { get; }
    LocalDate To { get; }
    ModProviderType ModProviderType { get; }
    string[]? ModIds { get; }
    string[]? GameVersions { get; }
    string[]? ModuleIds { get; }
    string[]? ModuleVersions { get; }
}

#pragma warning disable MSG0003
internal abstract class BaseGetCrashReportsPerDateQueryHandler<TQuery, TEntity>(
#pragma warning restore MSG0003
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<TQuery, List<StatisticsCrashReportsPerDateModel>>
    where TQuery : class, IAppQuery<List<StatisticsCrashReportsPerDateModel>>, IStatisticsCrashReportsPerDateQuery
    where TEntity : StatisticsCrashReportsPerDateEntity, IEntity
{
    public async ValueTask<Result<List<StatisticsCrashReportsPerDateModel>?>> Handle(TQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var result = await unitOfRead.Query<TEntity>()
            .Where(x => x.Date >= query.From && x.Date <= query.To && x.ModProviderType == query.ModProviderType)
            .WhereIf(query.ModIds is { Length: > 0 }, x => query.ModIds!.Contains((string) x.ModId))
            .WhereIf(query.GameVersions is { Length: > 0 }, x => query.GameVersions!.Contains((string) x.GameVersion))
            .WhereIf(query.ModuleIds is { Length: > 0 }, x => query.ModuleIds!.Contains((string) x.ModuleId))
            .WhereIf(query.ModuleVersions is { Length: > 0 }, x => query.ModuleVersions!.Contains((string) x.ModuleVersion))
            .OrderBy(y => y.Date).ThenBy(y => y.ModuleId).ThenBy(y => y.ModuleVersion)
            .Select(x => new StatisticsCrashReportsPerDateModel
            {
                Date = x.Date,
                GameVersion = x.GameVersion,
                ModId = x.ModId,
                ModuleId = x.ModuleId,
                ModuleVersion = x.ModuleVersion,
                Count = x.Count,
            }).ToListAsync(ct);
        return result;
    }
}