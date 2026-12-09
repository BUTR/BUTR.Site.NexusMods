using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.Shared.Events;

/// <summary>
/// Sends through the delivery job rather than inline, so a row has one sender and the scheduled run can never
/// deliver it a second time.
/// </summary>
[ScopedService<IAfterCommitAppEventHandler<DeliveryQueuedEvent>>]
internal sealed class DeliveryQueuedEventHandler(
    IDeliveryTrigger deliveryTrigger) : IAfterCommitAppEventHandler<DeliveryQueuedEvent>
{
    public async ValueTask Handle(DeliveryQueuedEvent evt, CancellationToken ct) =>
        await deliveryTrigger.TriggerAsync(evt.Queue, evt.TenantId, ct);
}
