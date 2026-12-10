using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Notifications.Services;

public interface IModuleDistributionNotifier
{
    /// <summary>Queues the notifications in <paramref name="unitOfWrite"/>, so they exist only if the processing commits.</summary>
    Task NotifyNewExposuresAsync(
        IUnitOfWrite unitOfWrite,
        ModProviderType provider,
        ModProviderModId providerModId,
        IReadOnlyCollection<ModuleId> newlyExposedModuleIds,
        CancellationToken ct);
}