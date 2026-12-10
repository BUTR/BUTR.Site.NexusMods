using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessSteamWorkshopItemsSample;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class SteamWorkshopItemSampleProcessorJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    private const int SampleSize = 10;

    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromHours(1));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new ProcessSteamWorkshopItemsSampleCommand(SampleSize), ct);
        if (context.TrySetFailure(result, "Workshop item sample processing"))
            return;

        var (processed, exceptions) = result.Value;

        context.Result = $"Processed {processed} workshop items (sample of {SampleSize}). Failed {exceptions.Count} items.{(exceptions.Count > 0 ? $"\n{string.Join('\n', exceptions)}" : string.Empty)}";
        context.SetIsSuccess(exceptions.Count == 0);
    }
}