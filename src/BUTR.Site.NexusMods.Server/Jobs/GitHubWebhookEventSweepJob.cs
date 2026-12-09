using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.GitHub.Commands.SweepWebhookEvents;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class GitHubWebhookEventSweepJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(TenantId.None);
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new SweepGitHubWebhookEventsCommand(), ct);

        if (context.TrySetFailure(result, "GitHub webhook sweep"))
            return;

        context.Result = $"Reprocessed {result.Value} pending GitHub webhook event(s)";
        context.SetIsSuccess(true);
    }
}