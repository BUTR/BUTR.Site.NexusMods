using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateCrashReportsPerMonth;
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
internal sealed class CrashReportsPerMonthAnalyzerJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    // First month with crash reports; used as the floor when the rollup table is empty (first run).
    private static readonly LocalDate Floor = new(2022, 7, 1);

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var (months, rows, failure) = await HandleTenantAsync(scope, ct);

        if (failure is not null)
        {
            context.Result = $"Updated {rows} statistics rows across {months} month(s), then {failure}";
            context.SetIsSuccess(false);
            return;
        }

        context.Result = $"Updated {rows} statistics rows across {months} month(s)";
        context.SetIsSuccess(true);
    }

    public static IEnumerable<LocalDate> EachMonthFirstDay(LocalDate from, LocalDate toInclusive)
    {
        if (toInclusive < from) yield break;

        var d = new LocalDate(from.Year, from.Month, 1);
        var end = new LocalDate(toInclusive.Year, toInclusive.Month, 1);

        for (; d <= end; d = d.PlusMonths(1))
            yield return d;
    }

    private async Task<(int Months, int Rows, string? Failure)> HandleTenantAsync(AsyncServiceScope scope, CancellationToken ct)
    {
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var unitOfWorkFactory = scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();

        var today = SystemClock.Instance.GetCurrentInstant().InUtc().Date;

        // Resumes from the last stored month (recomputed since it may have been in progress at the last run), or the
        // floor when the table is empty. In steady state only the current month is redone.
        LocalDate lastStored;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead())
        {
            lastStored = await unitOfRead.Query<StatisticsCrashReportsPerMonthEntity>()
                .MaxAsync(x => (LocalDate?) x.Date, ct) ?? Floor;
        }

        var months = 0;
        var rows = 0;
        foreach (var monthStart in EachMonthFirstDay(lastStored, today))
        {
            var result = await commandDispatcher.SendAsync(new UpdateCrashReportsPerMonthCommand(monthStart), ct);
            // Stop at the first failed month: storing later months would move the resume point past it.
            if (result.IsFailure)
                return (months, rows, $"failed on {monthStart:uuuu-MM}: {result.Error.Message}");

            rows += result.Value;
            months++;
        }
        return (months, rows, null);
    }
}