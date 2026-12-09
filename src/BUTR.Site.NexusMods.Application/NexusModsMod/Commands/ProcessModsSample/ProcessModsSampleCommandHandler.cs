using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.Extensions.Options;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessModsSample;

internal sealed class ProcessModsSampleCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    INexusModsApiV3Client nexusModsApiV3Client,
    INexusModsModProcessor nexusModsModProcessor,
    IOptions<NexusModsOptions> options) : IAppCommandHandler<ProcessModsSampleCommand, (int Processed, List<Exception> Exceptions)>
{
    public async ValueTask<Result<(int Processed, List<Exception> Exceptions)>> Handle(ProcessModsSampleCommand command, CancellationToken ct)
    {
        const int batchWindowSize = 2000;
        const int maxWindows = 10;

        var tenant = tenantContextAccessor.Current;
        var gameId = TenantUtils.FromTenantToNexusModsId(tenant);

        var processed = 0;
        var exceptions = new List<Exception>();

        if (gameId is null || ManifestFormats.FromTenant(tenant) is null)
            return (processed, exceptions);

        var limit = command.Limit;
        var windowStart = 1;
        for (var window = 0; window < maxWindows && processed < limit && !ct.IsCancellationRequested; window++)
        {
            var windowModIds = new NexusModsModId[batchWindowSize];
            for (var i = 0; i < batchWindowSize; i++)
                windowModIds[i] = NexusModsModId.From(windowStart + i);
            windowStart += batchWindowSize;

            var batch = await nexusModsApiV3Client.GetModsBatchAsync(gameId.Value, windowModIds, options.Value.ApiKey, ct);
            if (batch is null)
            {
                exceptions.Add(new Exception($"Failed to resolve mods batch starting at mod id {windowStart - batchWindowSize}"));
                break;
            }

            foreach (var modId in windowModIds)
            {
                if (processed >= limit || ct.IsCancellationRequested)
                    break;

                if (!batch.TryGetValue(modId, out var modDetail) || modDetail.Status != NexusModsModStatus.Published)
                    continue;

                try
                {
                    var result = await nexusModsModProcessor.ProcessModAsync(modId, ct);
                    if (result.Processed)
                        processed++;
                    exceptions.AddRange(result.Exceptions);
                }
                catch (Exception e) when (NexusModsModProcessor.StopsRun(e))
                {
                    exceptions.Add(e);
                    return (processed, exceptions);
                }
                catch (Exception e)
                {
                    exceptions.Add(new Exception($"Mod Id: {modId}", e));
                }
            }
        }

        return (processed, exceptions);
    }
}