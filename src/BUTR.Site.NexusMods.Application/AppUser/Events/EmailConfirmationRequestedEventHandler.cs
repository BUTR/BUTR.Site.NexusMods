using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Events;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Events;

[ScopedService<IBeforeCommitAppEventHandler<EmailConfirmationRequestedEvent>>]
internal sealed class EmailConfirmationRequestedEventHandler(
    TimeProvider timeProvider) : IBeforeCommitAppEventHandler<EmailConfirmationRequestedEvent>
{
    public ValueTask Handle(EmailConfirmationRequestedEvent evt, CancellationToken ct)
    {
        evt.GetUnitOfWrite().Add(EmailConfirmationDeliveryEntity.Create(evt.UserId, timeProvider.GetCurrentInstant()));
        return ValueTask.CompletedTask;
    }
}
