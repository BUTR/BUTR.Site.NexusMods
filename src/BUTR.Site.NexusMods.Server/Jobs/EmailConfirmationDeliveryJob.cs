using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.AppUser.Commands.DeliverPendingEmailConfirmations;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class EmailConfirmationDeliveryJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(TenantId.None);
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new DeliverPendingEmailConfirmationsCommand(), ct);
        if (context.TrySetFailure(result, "Email confirmation delivery"))
            return;

        context.Result = $"Sent {result.Value} confirmation emails";
        context.SetIsSuccess(true);
    }
}
