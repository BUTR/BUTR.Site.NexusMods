using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateCrashReportsPerDay;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NodaTime;

using Quartz;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class CrashReportsPerDayAnalyzerJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    // No crash reports exist before this; used as the floor when the rollup table is empty (first run).
    private static readonly LocalDate Floor = new(2022, 7, 5);

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var (days, rows, failure) = await HandleTenantAsync(scope, ct);

        if (failure is not null)
        {
            context.Result = $"Updated {rows} statistics rows across {days} day(s), then {failure}";
            context.SetIsSuccess(false);
            return;
        }

        context.Result = $"Updated {rows} statistics rows across {days} day(s)";
        context.SetIsSuccess(true);
    }

    public static IEnumerable<LocalDate> EachDay(LocalDate from, LocalDate toInclusive)
    {
        if (toInclusive < from) yield break;

        for (var d = from; d <= toInclusive; d = d.PlusDays(1))
            yield return d;
    }

    private async Task<(int Days, int Rows, string? Failure)> HandleTenantAsync(AsyncServiceScope scope, CancellationToken ct)
    {
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var unitOfWorkFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();

        var today = SystemClock.Instance.GetCurrentInstant().InUtc().Date;

        // Resumes from the last stored day (recomputed since it may still have been receiving reports at the last run),
        // or the floor when the table is empty. In steady state only a day or two is redone.
        LocalDate lastStored;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead())
        {
            lastStored = await unitOfRead.Query<StatisticsCrashReportsPerDayEntity>()
                .MaxAsync(x => (LocalDate?) x.Date, ct) ?? Floor;
        }

        var days = 0;
        var rows = 0;
        foreach (var day in EachDay(lastStored, today))
        {
            var result = await commandDispatcher.SendAsync(new UpdateCrashReportsPerDayCommand(day), ct);
            // Stop at the first failed day: storing later days would move the resume point past it.
            if (result.IsFailure)
                return (days, rows, $"failed on {day:uuuu-MM-dd}: {result.Error.Message}");

            rows += result.Value;
            days++;
        }
        return (days, rows, null);
    }
}