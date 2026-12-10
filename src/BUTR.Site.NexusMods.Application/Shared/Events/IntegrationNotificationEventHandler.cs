using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Shared.Events;

[ScopedService<
    IBeforeCommitAppEventHandler<IntegrationLinkedEvent>,
    IBeforeCommitAppEventHandler<IntegrationRemovedEvent>,
    IBeforeCommitAppEventHandler<IntegrationDetachedEvent>,
    IBeforeCommitAppEventHandler<IntegrationNeedsReauthEvent>>]
internal sealed class IntegrationNotificationEventHandler(
    INotificationService notificationService,
    TimeProvider timeProvider) :
    IBeforeCommitAppEventHandler<IntegrationLinkedEvent>,
    IBeforeCommitAppEventHandler<IntegrationRemovedEvent>,
    IBeforeCommitAppEventHandler<IntegrationDetachedEvent>,
    IBeforeCommitAppEventHandler<IntegrationNeedsReauthEvent>
{
    internal static NotificationMessage LinkedMessage(IntegrationType type) => new(
        $"{type.DisplayName()} account linked",
        $"A {type.DisplayName()} account was just linked to your BUTR account. If this wasn't you, detach it from your account settings.");

    internal static NotificationMessage RemovedMessage(IntegrationType type) => new(
        $"{type.DisplayName()} account disconnected",
        $"Your {type.DisplayName()} account was just disconnected from your BUTR account. If this wasn't you, secure your account.");

    internal static NotificationMessage DetachedMessage(IntegrationType type) => new(
        $"{type.DisplayName()} account detached",
        $"Your {type.DisplayName()} account was just detached into its own account. If this wasn't you, secure your account.");

    internal static NotificationMessage NeedsReauthMessage(IntegrationType type) => new(
        $"{type.DisplayName()} needs re-authentication",
        $"Your {type.DisplayName()} connection stopped working and needs to be re-authenticated. Open your BUTR account settings and reconnect {type.DisplayName()}.");

    public async ValueTask Handle(IntegrationLinkedEvent evt, CancellationToken ct) =>
        await notificationService.EnqueueAsync(evt.GetUnitOfWrite(), [evt.UserId], NotificationType.IntegrationLinked, LinkedMessage(evt.IntegrationType), ct);

    public async ValueTask Handle(IntegrationRemovedEvent evt, CancellationToken ct) =>
        await notificationService.EnqueueAsync(evt.GetUnitOfWrite(), [evt.UserId], NotificationType.IntegrationUnlinked, RemovedMessage(evt.IntegrationType), ct);

    public async ValueTask Handle(IntegrationDetachedEvent evt, CancellationToken ct) =>
        await notificationService.EnqueueAsync(evt.GetUnitOfWrite(), [evt.UserId], NotificationType.IntegrationUnlinked, DetachedMessage(evt.IntegrationType), ct);

    public async ValueTask Handle(IntegrationNeedsReauthEvent evt, CancellationToken ct)
    {
        var unitOfWrite = evt.GetUnitOfWrite();
        await notificationService.EnqueueAsync(unitOfWrite, [evt.UserId], NotificationType.IntegrationNeedsReauth, NeedsReauthMessage(evt.IntegrationType), ct);

        // Stamped once the alert is queued: the delivery job owns retries from here.
        var integration = await unitOfWrite.Query<IntegrationEntity>()
            .FirstOrDefaultAsync(x => x.UserId == evt.UserId && x.IntegrationType == evt.IntegrationType, ct);
        integration?.MarkReauthNotified(timeProvider.GetCurrentInstant());
    }
}
