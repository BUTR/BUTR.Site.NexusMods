using BUTR.Site.NexusMods.Application.CrashReport.Commands.ReconcileCrashReportSearch;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class CrashReportSearchReconciliationJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromHours(6));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new ReconcileCrashReportSearchCommand(), ct);
        if (context.TrySetFailure(result, "Crash report search reconciliation"))
            return;

        context.Result = $"Reconciled {result.Value} crash report search rows";
        context.SetIsSuccess(true);
    }
}