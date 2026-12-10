using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Services;

internal interface INexusModsModProcessor
{
    Task<ModProcessResult> ProcessModAsync(NexusModsModId modId, CancellationToken ct);

    // latestFileUpdate: the provider's newest-upload timestamp for the mod when the caller already has it
    // (updated.json); lets the processor skip listing a mod it has processed since, without any API call.
    Task<ModProcessResult> ProcessModAsync(NexusModsModId modId, Instant? latestFileUpdate, CancellationToken ct);
}