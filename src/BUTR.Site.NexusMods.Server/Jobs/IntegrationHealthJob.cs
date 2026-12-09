using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Shared.Commands.ValidateIntegrations;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class IntegrationHealthJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(TenantId.None);
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new ValidateIntegrationsCommand(), ct);

        if (context.TrySetFailure(result, "Integration health sweep"))
            return;

        context.Result = $"Validated {result.Value} integration credentials";
        context.SetIsSuccess(true);
    }
}