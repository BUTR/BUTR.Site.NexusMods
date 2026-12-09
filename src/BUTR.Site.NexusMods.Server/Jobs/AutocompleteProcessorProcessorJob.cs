using BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportExceptionTypes;
using BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportGameVersions;
using BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleIds;
using BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleIdVersionPairs;
using BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateCrashReportModuleVersions;
using BUTR.Site.NexusMods.Application.Autocomplete.Commands.UpdateLinkedModuleIdsMods;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;

using Quartz;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Jobs;

[DisallowConcurrentExecution]
internal sealed class AutocompleteProcessorProcessorJob(IServiceScopeFactory serviceScopeFactory) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        using var ctsTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, ctsTimeout.Token);
        var ct = cts.Token;

        await using var scope = serviceScopeFactory.CreateAsyncScope().WithTenant(context.GetTenant());
        var (updated, failures) = await HandleTenantAsync(scope, ct);

        context.Result = $"Updated {updated} autocomplete entries. Failed {failures.Count} updates."
            + (failures.Count > 0 ? $"\n{string.Join('\n', failures)}" : string.Empty);
        context.SetIsSuccess(failures.Count == 0);
    }

    private static async Task<(int Updated, List<string> Failures)> HandleTenantAsync(AsyncServiceScope scope, CancellationToken ct)
    {
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();

        IAppCommand<int>[] commands =
        [
            new UpdateCrashReportGameVersionsCommand(),
            new UpdateCrashReportModuleIdsCommand(),
            new UpdateCrashReportModuleVersionsCommand(),
            new UpdateCrashReportModuleIdVersionPairsCommand(),
            new UpdateCrashReportExceptionTypesCommand(),
            new UpdateLinkedModuleIdsModsCommand(),
        ];

        // The updates are independent, so one failure does not skip the rest.
        var updated = 0;
        var failures = new List<string>();
        foreach (var command in commands)
        {
            var result = await commandDispatcher.SendAsync(command, ct);
            if (result.IsFailure)
                failures.Add($"{command.GetType().Name}: {result.Error.Message}");
            else
                updated += result.Value;
        }
        return (updated, failures);
    }
}