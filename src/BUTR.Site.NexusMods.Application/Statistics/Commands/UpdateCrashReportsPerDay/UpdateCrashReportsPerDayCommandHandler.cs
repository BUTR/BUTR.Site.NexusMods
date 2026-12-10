using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateCrashReportsPerDay;

internal sealed class UpdateCrashReportsPerDayCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UpdateCrashReportsPerDayCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateCrashReportsPerDayCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var day = command.Day;

        var start = day.AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();
        var end = day.PlusDays(1).AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();

        var counts = await CrashReportModuleAggregation.CountInvolvedModulesAsync(unitOfWrite, start, end, ct);
        var statistics = counts.Select(x => new StatisticsCrashReportsPerDayEntity
        {
            TenantId = tenant,
            Date = day,
            GameVersion = x.GameVersion,
            ModProviderType = x.ModProviderType,
            ModId = x.ModId,
            ModuleId = x.ModuleId,
            ModuleVersion = x.ModuleVersion,
            Count = x.Count,
        }).ToList();

        return await unitOfWrite.ReplaceAllAsync(
            x => x.Date.Day == day.Day && x.Date.Month == day.Month && x.Date.Year == day.Year,
            statistics, ct);
    }
}