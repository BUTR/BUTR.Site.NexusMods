using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateCrashReportsPerMonth;

internal sealed class UpdateCrashReportsPerMonthCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UpdateCrashReportsPerMonthCommand, int>
{
    public async ValueTask<Result<int>> Handle(UpdateCrashReportsPerMonthCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        var monthStart = new LocalDate(command.Month.Year, command.Month.Month, 1);
        var monthEnd = monthStart.PlusMonths(1);

        var startInstant = monthStart.AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();
        var endInstant = monthEnd.AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var counts = await CrashReportModuleAggregation.CountInvolvedModulesAsync(unitOfWrite, startInstant, endInstant, ct);
        var statistics = counts.Select(x => new StatisticsCrashReportsPerMonthEntity
        {
            TenantId = tenant,
            Date = monthStart,
            GameVersion = x.GameVersion,
            ModProviderType = x.ModProviderType,
            ModId = x.ModId,
            ModuleId = x.ModuleId,
            ModuleVersion = x.ModuleVersion,
            Count = x.Count,
        }).ToList();

        return await unitOfWrite.ReplaceAllAsync(x => x.Date == monthStart, statistics, ct);
    }
}