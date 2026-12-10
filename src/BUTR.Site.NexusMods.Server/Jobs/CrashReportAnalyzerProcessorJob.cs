using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Statistics.Commands.UpdateInvolvedModules;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class CrashReportAnalyzerProcessorJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new UpdateInvolvedModulesCommand(), ct);
        if (context.TrySetFailure(result, "Involved-module statistics update"))
            return;

        context.Result = $"Updated {result.Value} involved-module statistics rows";
        context.SetIsSuccess(true);
    }
}