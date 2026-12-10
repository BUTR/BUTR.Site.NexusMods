using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Commands.CleanupEventing;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class EventingCleanupJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(30));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new CleanupEventingCommand(), ct);
        if (context.TrySetFailure(result, "Eventing cleanup"))
            return;

        context.Result = $"Deleted {result.Value} eventing rows";
        context.SetIsSuccess(true);
    }
}