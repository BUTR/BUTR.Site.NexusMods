using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;


namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateInvolvedModules;

internal sealed class UpdateInvolvedModulesCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UpdateInvolvedModulesCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateInvolvedModulesCommand command, CancellationToken ct)
    {
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var statistics = await GetStatisticsDataAsync(ct);

        return await unitOfWrite.ReplaceAllAsync(x => true, statistics, ct);
    }

    private async Task<List<StatisticsCrashScoreInvolvedEntity>> GetStatisticsDataAsync(CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var rows = await unitOfRead.Query<CrashReportToModuleEntity>()
            .GroupBy(x => new
            {
                x.CrashReport.GameVersion,
                x.ModuleId,
                Version = x.ModuleVersion,
            })
            .Select(g => new
            {
                g.Key.GameVersion,
                g.Key.ModuleId,
                g.Key.Version,
                InvolvedCount = g.Count(x => x.InvolvedIndex != null),
                NotInvolvedCount = g.Count(x => x.InvolvedIndex == null),
                TotalCount = g.Count(),
            })
            .ToListAsync(ct);

        return rows.Select(r => new StatisticsCrashScoreInvolvedEntity
        {
            TenantId = tenant,
            Id = Guid.CreateVersion7(),
            GameVersion = r.GameVersion,
            ModuleId = r.ModuleId,
            ModuleVersion = r.Version,
            InvolvedCount = r.InvolvedCount,
            NotInvolvedCount = r.NotInvolvedCount,
            TotalCount = r.TotalCount,
            RawValue = r.InvolvedCount,
            Score = r.TotalCount == 0 ? 0 : (double) r.InvolvedCount / r.TotalCount,
        }).ToList();
    }
}