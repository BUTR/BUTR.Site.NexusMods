using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessUpdatedSteamWorkshopItems;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class SteamWorkshopItemUpdatesProcessorJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromHours(6));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new ProcessUpdatedSteamWorkshopItemsCommand(), ct);
        if (context.TrySetFailure(result, "Updated workshop item processing"))
            return;

        var (processed, exceptions) = result.Value;

        context.Result = $"Processed {processed} workshop items. Failed {exceptions.Count} items.{(exceptions.Count > 0 ? $"\n{string.Join('\n', exceptions)}" : string.Empty)}";
        context.SetIsSuccess(exceptions.Count == 0);
    }
}