using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.CrashReport.Events;

/// <summary>
/// Writes the event-feed rows, webhook deliveries and owner notifications for a new crash report in the ingest
/// transaction. Fingerprint novelty is decided here because after commit the whole batch is visible.
/// </summary>
[ScopedService<IBeforeCommitAppEventHandler<CrashReportCreatedEvent>>]
internal sealed class CrashReportEventLogEventHandler(
    INotificationService notificationService,
    TimeProvider timeProvider) : IBeforeCommitAppEventHandler<CrashReportCreatedEvent>
{
    public async ValueTask Handle(CrashReportCreatedEvent evt, CancellationToken ct)
    {
        var unitOfWrite = evt.GetUnitOfWrite();
        var crashReport = evt.Entity;
        var tenant = crashReport.TenantId;
        var now = timeProvider.GetCurrentInstant();

        var search = CrashReportSearchEntity.Create(crashReport);
        var fingerprint = search.Fingerprint;

        var payloadJson = JsonSerializer.Serialize(new CrashReportEventData(
            crashReport.Id.Value,
            fingerprint,
            (string) crashReport.GameVersion,
            (string) search.LastExceptionTypeId,
            (string) crashReport.Url), SerializerContext.Default.CrashReportEventData);

        // Flushes the search rows of earlier reports in this transaction, so only the first report of a new fingerprint counts.
        // Rows still without a fingerprint wait for the reconciliation job; until then no fingerprint can be called new.
        await unitOfWrite.SaveChangesAsync(ct);
        var isNewFingerprint = fingerprint.Length > 0 && !await unitOfWrite.Query<CrashReportSearchEntity>()
            .AnyAsync(x => (x.Fingerprint == fingerprint || x.Fingerprint == "") && x.Id != crashReport.Id, ct);

        var createdEvent = EventLogEntity.Create(tenant, KnownEventTypes.CrashReportCreated, payloadJson, search.ModuleIds, search.ModPairs, now);
        unitOfWrite.Add(createdEvent);

        EventLogEntity? fingerprintEvent = null;
        if (isNewFingerprint)
        {
            fingerprintEvent = EventLogEntity.Create(tenant, KnownEventTypes.CrashReportFingerprintNew, payloadJson, search.ModuleIds, search.ModPairs, now);
            unitOfWrite.Add(fingerprintEvent);
        }

        var involvedModules = crashReport.Modules.Where(x => x.InvolvedIndex is not null).ToList();
        var involvedModuleIds = involvedModules.Select(x => x.ModuleId).Distinct().ToList();
        var involvedModPairs = involvedModules
            .Where(x => x.ModProviderType is not null && x.ModId is not null)
            .Select(x => (x.ModProviderType!.Value, x.ModId!.Value))
            .Distinct()
            .ToList();

        var ownerUserIds = involvedModuleIds.Count == 0 && involvedModPairs.Count == 0
            ? new List<AppUserId>()
            : await UserModAccess.UsersSeeingModules(unitOfWrite, involvedModuleIds, involvedModPairs).ToListAsync(ct);

        var staffUserIds = await (from g in unitOfWrite.Query<AppUserRoleGrantEntity>()
                                  join i in unitOfWrite.Query<IntegrationEntity>() on new { g.IntegrationType, g.IntegrationUserId } equals new { i.IntegrationType, i.IntegrationUserId }
                                  select i.UserId)
            .Distinct()
            .ToListAsync(ct);

        var recipientUserIds = ownerUserIds.Concat(staffUserIds).Distinct().ToList();
        if (recipientUserIds.Count > 0)
        {
            var subscriptions = await unitOfWrite.Query<WebhookSubscriptionEntity>()
                .Where(x => x.Enabled && recipientUserIds.Contains(x.UserId))
                .Select(x => new { x.SubscriptionId, x.EventTypes })
                .ToListAsync(ct);

            foreach (var sub in subscriptions)
            {
                if (Accepts(sub.EventTypes, KnownEventTypes.CrashReportCreated))
                    unitOfWrite.Add(WebhookDeliveryEntity.Create(tenant, sub.SubscriptionId, createdEvent.EventId, now));

                if (fingerprintEvent is not null && Accepts(sub.EventTypes, KnownEventTypes.CrashReportFingerprintNew))
                    unitOfWrite.Add(WebhookDeliveryEntity.Create(tenant, sub.SubscriptionId, fingerprintEvent.EventId, now));
            }
        }

        if (ownerUserIds.Count == 0)
            return;

        // The link goes before the exception: length-limited channels truncate from the end.
        var details = $"View it: {crashReport.Url}\nGame version: {crashReport.GameVersion}\nException: {crashReport.Exception}";
        await notificationService.EnqueueAsync(unitOfWrite, ownerUserIds, NotificationType.NewCrashReport, new NotificationMessage(
            "New crash report involving your mod",
            $"A new crash report was filed that involves a module you maintain.\n\n{details}"), ct);

        if (isNewFingerprint)
            await notificationService.EnqueueAsync(unitOfWrite, ownerUserIds, NotificationType.NewCrashReportFingerprint, new NotificationMessage(
                "New unique crash report involving your mod",
                $"A crash report with a signature not seen before was filed, involving a module you maintain.\n\n{details}"), ct);
    }

    private static bool Accepts(string[] eventTypes, string type) => eventTypes.Length == 0 || eventTypes.Contains(type);
}
