using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessMods;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class NexusModsModFileProcessorJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromDays(1));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
        var result = await commandDispatcher.SendAsync(new ProcessModsCommand(), ct);
        if (context.TrySetFailure(result, "Mod file processing"))
            return;

        var (processed, exceptions, deferred) = result.Value;

        // Deferred files are waiting on the provider (no readable archive yet); they are reported but do not fail the run.
        context.Result = $"Processed {processed} mods. Deferred {deferred.Count} files. Failed {exceptions.Count} files."
            + (deferred.Count > 0 ? $"\nDeferred:\n{string.Join('\n', deferred.Select(x => x.Message))}" : string.Empty)
            + (exceptions.Count > 0 ? $"\nFailed:\n{string.Join('\n', exceptions)}" : string.Empty);
        context.SetIsSuccess(exceptions.Count == 0);
    }
}