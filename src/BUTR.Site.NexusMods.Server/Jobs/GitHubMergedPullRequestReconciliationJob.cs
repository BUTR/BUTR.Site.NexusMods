using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.GitHub.Commands.ReconcileMergedPullRequests;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class GitHubMergedPullRequestReconciliationJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(TenantId.None);
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new ReconcileGitHubMergedPullRequestsCommand(), ct);

        if (context.TrySetFailure(result, "GitHub PR reconciliation"))
            return;

        var (applied, failures) = result.Value!;
        context.Result = $"Auto-resolved {applied} crash report group(s) from merged pull requests. Failed {failures.Count}."
            + (failures.Count > 0 ? $"\nFailed:\n{string.Join('\n', failures)}" : string.Empty);
        context.SetIsSuccess(failures.Count == 0);
    }
}