using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

/// <summary>Starts a delivery job run now. Best effort: the job's own schedule picks up anything a missed trigger leaves.</summary>
public interface IDeliveryTrigger
{
    Task TriggerAsync(DeliveryQueue queue, TenantId tenant, CancellationToken ct);
}
