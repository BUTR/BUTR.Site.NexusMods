# Eventing, jobs, and background work

Work that runs outside the HTTP request/response path is split across four subsystems:

| Part | Where | Runs |
|---|---|---|
| Domain events | [Domain/Events](../src/BUTR.Site.NexusMods.Domain/Events), [Application/Events](../src/BUTR.Site.NexusMods.Application/Events) | In-process during the write that raised them and immediately after commit |
| Outbox delivery | Outbox tables, drained by delivery jobs | Immediately after commit, then every minute for retries |
| Quartz jobs | [Server/Jobs](../src/BUTR.Site.NexusMods.Server/Jobs) | On a cron schedule, at startup, or manually |
| Hosted services | [Server/BackgroundServices](../src/BUTR.Site.NexusMods.Server/BackgroundServices) | For the lifetime of the process |

See [domain.md](domain.md) for entity and event definitions, [persistence.md](persistence.md) for the unit of write and database schema, and [architecture.md](architecture.md) for the overall project layout.

## Contents

- [Domain events](#domain-events)
- [Outbox delivery](#outbox-delivery)
- [Outgoing webhooks](#outgoing-webhooks)
- [Notifications](#notifications)
- [Email confirmations and templates](#email-confirmations-and-templates)
- [Incoming webhooks](#incoming-webhooks)
- [Quartz jobs](#quartz-jobs)
- [Hosted services](#hosted-services)
- [Known gaps](#known-gaps)

## Domain events

### Raising and harvesting events

Domain events are records implementing the [`IAppEvent`](../src/BUTR.Site.NexusMods.Domain/Events/IAppEvent.cs) marker interface (which defines no members). Entities that raise events derive from [`EntityWithEvents`](../src/BUTR.Site.NexusMods.Domain/EntityWithEvents.cs), or from [`TenantWithEvents`](../src/BUTR.Site.NexusMods.Domain/TenantWithEvents.cs) when the entity is tenant-scoped. Domain methods queue events via the protected `AddDomainEvent` helper, storing them in a private list on the entity until a unit of write collects them:

```csharp
// IntegrationEntity
public void MarkRemoved() => AddDomainEvent(new IntegrationRemovedEvent(UserId, IntegrationType));
```

Events are not persisted in their own table; they live in memory for the duration of a single write. Any work that must survive a process crash is written to an outbox table instead (see [Outbox delivery](#outbox-delivery)).

[`UnitOfWrite`](../src/BUTR.Site.NexusMods.Server.Persistence/Repository/UnitOfWrite.cs) harvests events directly rather than through an EF Core interceptor:

| Write call | Events harvested from |
|---|---|
| `SaveChangesAsync` | Every entity in the change tracker |
| `UpsertAsync`, `AddOrUpdateAsync` | The entity passed in |
| `AddOrIgnoreAsync`, `AddOrIgnoreRangeAsync` | Only rows actually inserted |

Insert-or-ignore batches execute `ON CONFLICT DO NOTHING` with `RETURNING`. The unit of write compares the returned keys against the attempted entities and drops events for rows that already existed, while duplicate keys within a single batch raise their events only once. As a result, ingesting the same crash report twice raises `CrashReportCreatedEvent` only once.

By contrast, `UpsertAsync` always harvests events. [`IntegrationEntity.Create`](../src/BUTR.Site.NexusMods.Domain/Entities/IntegrationEntity.cs) relies on this behavior so re-linking an integration raises `IntegrationLinkedEvent` again.

### Two dispatch phases

[`IEventPublisher`](../src/BUTR.Site.NexusMods.Domain/Dispatch/IEventPublisher.cs), implemented by [`EventPublisher`](../src/BUTR.Site.NexusMods.Application/Dispatch/EventPublisher.cs), dispatches every harvested event through two phases:

| Phase | Handler interface | Runs | If a handler throws |
|---|---|---|---|
| Before commit | [`IBeforeCommitAppEventHandler<TEvent>`](../src/BUTR.Site.NexusMods.Application/Events/IBeforeCommitAppEventHandler.cs) | Inside the writer's open transaction | The entire write rolls back and the exception propagates to the caller |
| After commit | [`IAfterCommitAppEventHandler<TEvent>`](../src/BUTR.Site.NexusMods.Application/Events/IAfterCommitAppEventHandler.cs) | After commit, outside any transaction | `EventPublisher` logs the error and continues to the next handler |

Each phase has a clear boundary:

- Before-commit handlers write only to the database (derived tables or outbox rows), ensuring no side effect escapes if the transaction rolls back.
- After-commit handlers run best-effort side effects that follow a committed write without delivery guarantees, such as cache eviction.
- External side effects that require reliable delivery must be written to an outbox row inside a before-commit handler.

Before-commit handlers access the writer's unit of write via `evt.GetUnitOfWrite()`. [`AppEventUnitOfWriteExtensions`](../src/BUTR.Site.NexusMods.Application/Dispatch/AppEventUnitOfWriteExtensions.cs) tracks this association in a `ConditionalWeakTable` that `EventPublisher` populates before invoking handlers and clears afterward. Calling `GetUnitOfWrite()` outside an active publish throws `InvalidOperationException`.

### Transaction lifecycle, rollback, and ordering

`ExecuteInTransactionAsync` runs the caller's delegate, flushes pending upserts, and then executes before-commit handlers in rounds:

1. Publish queued events to before-commit handlers.
2. Persist changes made by those handlers and harvest any newly raised events.
3. Repeat while new events exist, up to 16 rounds. Reaching round 17 throws `InvalidOperationException` to break cyclic handler loops.
4. Commit the transaction.
5. Publish all harvested events, in harvest order, to after-commit handlers.

Calling `SaveChangesAsync` outside an explicit transaction wraps itself in `ExecuteInTransactionAsync` and follows the same steps. Inside an already-open transaction, `SaveChangesAsync` only flushes changes and harvests events, leaving after-commit dispatch until the outer transaction commits.

If the operation, a before-commit handler, or the commit fails, the unit of write calls `RestoreHarvestedDomainEvents` to put each event back on its originating entity and clears pending upsert batches. Retrying the write with the same entity instances raises those events again.

Guarantees and ordering:

- Before-commit work commits atomically with the write that raised the event.
- After-commit work is best effort: a crash between commit and handler execution drops it, and a failing handler does not block subsequent handlers.
- Within a phase, `EventPublisher` processes events sequentially in harvest order. For a given event, handlers run in the order returned by `IServiceProvider.GetServices`, with no explicit ordering contract between handlers of the same event.
- [EventPublisherTests](../src/BUTR.Site.NexusMods.Server.Tests/Eventing/EventPublisherTests.cs) verifies dispatch ordering and after-commit error isolation.

### Writing a handler

1. Place the handler in the feature's `Events` folder (for example, `Application/<Feature>/Events`).
2. Implement `IBeforeCommitAppEventHandler<TEvent>` or `IAfterCommitAppEventHandler<TEvent>`.
3. Register it with the source-generated DI attribute, such as `[ScopedService<IBeforeCommitAppEventHandler<RoleGrantedEvent>>]`. A single class can handle multiple events; [`IntegrationNotificationEventHandler`](../src/BUTR.Site.NexusMods.Application/Shared/Events/IntegrationNotificationEventHandler.cs) lists four interfaces in one attribute.
4. In a before-commit handler, perform all database writes through `evt.GetUnitOfWrite()`. Creating a separate unit of write breaks atomicity because its changes will not join the open transaction.
5. For work that leaves the process, insert an outbox row. For user notifications, call `INotificationService.EnqueueAsync` (see [Notifications](#notifications)).

```csharp
[ScopedService<IBeforeCommitAppEventHandler<RoleGrantedEvent>>]
internal sealed class RoleGrantedEventHandler(INotificationService notificationService)
    : IBeforeCommitAppEventHandler<RoleGrantedEvent>
{
    public async ValueTask Handle(RoleGrantedEvent evt, CancellationToken ct) =>
        await notificationService.EnqueueAsync(evt.GetUnitOfWrite(), [evt.UserId], NotificationType.RoleGranted, /* message */, ct);
}
```

### Handler inventory

| Event | Raised by | Handler | Phase | Behavior |
|---|---|---|---|---|
| `CrashReportCreatedEvent` | `CrashReportEntity.Create` | [CrashReportCreatedEventHandler](../src/BUTR.Site.NexusMods.Application/CrashReport/Events/CrashReportCreatedEventHandler.cs) | Before | Inserts the `CrashReportSearchEntity` row and its involved modules, then merges the report into the group rollup via `CrashReportGroupSearch.MergeAsync` |
| `CrashReportCreatedEvent` | Same | [CrashReportEventLogEventHandler](../src/BUTR.Site.NexusMods.Application/CrashReport/Events/CrashReportEventLogEventHandler.cs) | Before | Inserts event log rows, webhook delivery rows, and owner notifications (see the trace below) |
| `EmailConfirmationRequestedEvent` | `AppUserEntity` (on email change or confirmation resend) | [EmailConfirmationRequestedEventHandler](../src/BUTR.Site.NexusMods.Application/AppUser/Events/EmailConfirmationRequestedEventHandler.cs) | Before | Inserts an `EmailConfirmationDeliveryEntity` outbox row |
| `RoleGrantedEvent` | `AppUserRoleGrantEntity.MarkGranted` | [RoleGrantedEventHandler](../src/BUTR.Site.NexusMods.Application/AppUser/Events/RoleGrantedEventHandler.cs) | Before | Enqueues a `RoleGranted` notification |
| `UserTokenStateChangedEvent` | `AppUserEntity`, `AppUserRevokedTokenEntity` | [UserTokenStateChangedEventHandler](../src/BUTR.Site.NexusMods.Application/AppUser/Events/UserTokenStateChangedEventHandler.cs) | After | Evicts the user from `IUserTokenStateCache` |
| `IntegrationLinkedEvent` | `IntegrationEntity.Create` | [IntegrationNotificationEventHandler](../src/BUTR.Site.NexusMods.Application/Shared/Events/IntegrationNotificationEventHandler.cs) | Before | Enqueues an `IntegrationLinked` notification |
| `IntegrationRemovedEvent` | `IntegrationEntity.MarkRemoved` | Same | Before | Enqueues an `IntegrationUnlinked` notification |
| `IntegrationDetachedEvent` | `IntegrationEntity.MarkDetached` | Same | Before | Enqueues an `IntegrationUnlinked` notification |
| `IntegrationNeedsReauthEvent` | `IntegrationEntity.MarkInvalidated` | Same | Before | Enqueues an `IntegrationNeedsReauth` notification and stamps `ReauthNotifiedAt` |
| `WebhookAutoDisabledEvent` | `WebhookSubscriptionEntity.RecordFailure` | [WebhookAutoDisabledEventHandler](../src/BUTR.Site.NexusMods.Application/Eventing/Events/WebhookAutoDisabledEventHandler.cs) | Before | Enqueues a `WebhookDisabled` notification |
| `DeliveryQueuedEvent` | `OutboxDeliveryEntity.Enqueue` | [DeliveryQueuedEventHandler](../src/BUTR.Site.NexusMods.Application/Shared/Events/DeliveryQueuedEventHandler.cs) | After | Triggers the queue's delivery job immediately via `IDeliveryTrigger` |

Notes on specific handlers:

- `UserTokenStateChangedEventHandler` evicts the cache after commit so a concurrent request cannot repopulate `IUserTokenStateCache` from the uncommitted row.
- `IntegrationNeedsReauthEvent` repeats on every failing health sweep while `ReauthNotifiedAt` is empty. The handler stamps `ReauthNotifiedAt` in the same transaction as the notification row, handing retry responsibility over to the notification outbox.
- Four events are raised by domain entities but currently have no registered handlers: `ModRenamedEvent`, `ModsMergedEvent`, `ModListingSplitEvent`, and `ModProviderUserRenamedEvent`.

### End-to-end trace: a new crash report

This trace follows a crash report from ingestion through signed webhook delivery and user notification. See [crash-reports.md](crash-reports.md) for the ingestion details.

1. `CrashReportProcessorJob` runs hourly per tenant and dispatches `ProcessCrashReportsCommand`, which invokes [`CrashReportBatchedHandler`](../src/BUTR.Site.NexusMods.Application/CrashReport/Services/CrashReportBatchedHandler.cs).
2. `CrashReportEntity.Create` attaches a `CrashReportCreatedEvent` to each new report.
3. The batched handler writes the batch with `AddOrIgnoreRangeAsync` inside `ExecuteInTransactionAsync`, harvesting events only for rows actually inserted.
4. Round 1 invokes both before-commit handlers for `CrashReportCreatedEvent`. `CrashReportEventLogEventHandler`:
   - Flushes earlier rows with `SaveChangesAsync`, then checks whether another search row already has the same fingerprint so only the first report for a fingerprint counts as new (evaluated before commit, before the full batch is visible).
   - Inserts a `crash_report.created` `EventLogEntity`, plus a `crash_report.fingerprint.new` row when the fingerprint is new.
   - Resolves recipients: module owners with access to the involved modules (`UserModAccess.UsersSeeingModules`) and all users with a staff role grant.
   - Adds a `WebhookDeliveryEntity` for each enabled recipient subscription matching the event type.
   - Enqueues `NewCrashReport` notifications for module owners (and `NewCrashReportFingerprint` when the fingerprint is new).
5. Each outbox row raises `DeliveryQueuedEvent` in its factory method. Flushing after round 1 harvests those events; round 2 finds no before-commit handlers for them and exits the loop.
6. The transaction commits, persisting the crash reports, search rows, event logs, webhook deliveries, and notification deliveries atomically.
7. The after-commit phase invokes `DeliveryQueuedEventHandler`, which asks `QuartzDeliveryTrigger` to schedule one-time immediate runs of the tenant's `WebhookDeliveryJob` and the global `NotificationDeliveryJob`.
8. `WebhookDeliveryJob` dispatches `DeliverPendingWebhooksCommand`, which signs and POSTs each due delivery and saves each outcome.
9. `NotificationDeliveryJob` dispatches `DeliverPendingNotificationsCommand`, which sends each due notification over its configured channel.

```mermaid
sequenceDiagram
    participant Job as CrashReportProcessorJob
    participant Handler as CrashReportBatchedHandler
    participant UoW as UnitOfWrite
    participant Pub as EventPublisher
    participant H as Before-commit handlers
    participant DB as PostgreSQL
    participant Trig as QuartzDeliveryTrigger
    participant WJ as WebhookDeliveryJob
    participant NJ as NotificationDeliveryJob

    Job->>Handler: ProcessCrashReportsCommand
    Handler->>UoW: ExecuteInTransactionAsync(AddOrIgnoreRangeAsync(reports))
    UoW->>DB: INSERT ... ON CONFLICT DO NOTHING RETURNING
    UoW->>UoW: harvest CrashReportCreatedEvent of inserted rows
    UoW->>Pub: PublishBeforeCommitAsync (round 1)
    Pub->>H: CrashReportCreatedEventHandler, CrashReportEventLogEventHandler
    H->>UoW: add search rows, event log rows, webhook and notification deliveries
    UoW->>DB: SaveChanges, harvest DeliveryQueuedEvent
    UoW->>Pub: PublishBeforeCommitAsync (round 2, no handlers)
    UoW->>DB: COMMIT
    UoW->>Pub: PublishAfterCommitAsync
    Pub->>Trig: DeliveryQueuedEventHandler.TriggerAsync
    Trig->>WJ: schedule now (tenant group)
    Trig->>NJ: schedule now (global group)
    WJ->>DB: read due webhook deliveries, save each result
    NJ->>DB: read due notification deliveries, save each result
```

## Outbox delivery

### Outbox tables

All three outbox entities inherit from [`OutboxDeliveryEntity`](../src/BUTR.Site.NexusMods.Domain/Entities/OutboxDeliveryEntity.cs), an unmapped base class whose columns are mapped onto each derived table by [`OutboxDeliveryMapping.MapDeliveryState`](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations/OutboxDeliveryMapping.cs):

| Entity | Table | Queue | Tenant | Delivery job |
|---|---|---|---|---|
| `WebhookDeliveryEntity` | `eventing.webhook_delivery` | `Webhooks` | Per tenant | `WebhookDeliveryJob` |
| `NotificationDeliveryEntity` | `user.notification_delivery` | `Notifications` | None (users are global) | `NotificationDeliveryJob` |
| `EmailConfirmationDeliveryEntity` | `user.email_confirmation_delivery` | `EmailConfirmations` | None | `EmailConfirmationDeliveryJob` |

Each table shares the same state columns: `status`, `attempts`, `date_of_next_attempt`, `date_of_last_attempt`, `last_error` (truncated to 1024 characters), and `date_of_creation`.

[`DeliveryStatus`](../src/BUTR.Site.NexusMods.Domain/Enums/DeliveryStatus.cs) defines three states: `Pending` (queued or awaiting retry), `Sent` (accepted by the receiver), and `Dead` (terminal state when retries are exhausted or delivery is permanently impossible).

### Due rows and retries

The three delivery commands share the batching and backoff helpers in [`OutboxDelivery`](../src/BUTR.Site.NexusMods.Application/Shared/OutboxDelivery.cs):

- `Due` selects `Pending` rows with `NextAttemptAt <= now`, oldest first, up to the configured batch size.
- `Fail` either schedules the next retry with exponential-style backoff or marks the row `Dead` once the final attempt fails.
- After processing a full batch, `TriggerNextBatchAsync` schedules an immediate follow-up run so bursts do not wait for the next one-minute poll.
- Each command saves state after every row (or per user for email confirmations), preventing a canceled run from resending messages that already went out.

| Failed attempt | Delay before next attempt |
|---|---|
| 1 | 1 minute |
| 2 | 5 minutes |
| 3 | 15 minutes |
| 4 | 1 hour |
| 5 | 3 hours |
| 6 | 6 hours |
| 7 | 12 hours |
| 8 and later | 24 hours |

By default, rows are marked `Dead` on the eighth failed attempt, so the 24-hour step is only reached when `Eventing:MaxDeliveryAttempts` is configured above 8. That setting applies only to webhooks; notifications and email confirmations use the fixed constant `OutboxDelivery.MaxAttempts = 8`.

Because sending and persisting the result are separate steps, a process crash between them can cause at-least-once delivery. For webhooks, the delivery ID stays constant across retries so receivers can deduplicate.

### Immediate post-commit triggers

[`IDeliveryTrigger`](../src/BUTR.Site.NexusMods.Application/Shared/Services/IDeliveryTrigger.cs), implemented as a singleton by [`QuartzDeliveryTrigger`](../src/BUTR.Site.NexusMods.Server/Services/QuartzDeliveryTrigger.cs), kicks off delivery jobs right after commit:

- It resolves the queue to a Quartz job key using the event's tenant for webhooks and `TenantId.None` for notifications and email confirmations.
- It schedules a one-time trigger named `delivery-<guid>` to fire immediately.
- It maintains a set of job keys that already have a pending trigger and skips duplicate requests, since the queued run will pick up all rows committed before it starts. A key is removed when Quartz fires `OnJobToBeExecuted`.

`DeliveryQueuedEventHandler` always delegates to the job instead of sending inline so each outbox row has a single sender and cannot race with the scheduled poll. Because the immediate trigger is best effort, the every-minute cron schedule recovers any row whose trigger was lost.

### Retention

| Data | Rule | Cleaned up by |
|---|---|---|
| `Sent` webhook deliveries | Deleted after `SucceededRetentionDays` (7) | `EventingCleanupJob` |
| `Dead` webhook deliveries | Deleted after `DeadRetentionDays` (30) | `EventingCleanupJob` |
| Event log rows | Deleted after `EventRetentionDays` (30) | `EventingCleanupJob` |
| Finished notification and email confirmation rows | Deleted 30 days after creation (`OutboxDelivery.Retention`) | Each delivery command at the end of its run |
| Quartz execution log | Deleted after 30 days | `QuartzLogHistoryManagerExecutionLogsJob` |

The foreign key from `webhook_delivery` to `event` uses `ON DELETE CASCADE`, so when cleanup removes an event log row, PostgreSQL deletes all of its delivery rows, including any still pending.

## Outgoing webhooks

Users can subscribe to crash report events to receive signed HTTP POST deliveries at their endpoint. See [server-api.md](server-api.md) for the HTTP API surface.

### Event log

[`EventLogEntity`](../src/BUTR.Site.NexusMods.Domain/Entities/EventLogEntity.cs) is stored in `eventing.event`. Each row holds a UUIDv7 `EventId`, an event type, a JSON payload, and the `ModuleIds` and `ModPairs` arrays used for visibility filtering. [`KnownEventTypes`](../src/BUTR.Site.NexusMods.Application/Eventing/KnownEventTypes.cs) defines the two supported event types:

- `crash_report.created`
- `crash_report.fingerprint.new`

The JSON payload serializes [`CrashReportEventData`](../src/BUTR.Site.NexusMods.Application/Eventing/Models/CrashReportEventData.cs): crash report ID, fingerprint, game version, last exception type, and URL.

The same table backs the pull feed at `GET api/v1/events` ([EventsController](../src/BUTR.Site.NexusMods.Server/Controllers/EventsController.cs)). [`GetEventsSinceQueryHandler`](../src/BUTR.Site.NexusMods.Application/Eventing/Queries/GetEventsSince/GetEventsSinceQueryHandler.cs) paginates by an event ID cursor (default 100, maximum 200), optionally filters by module ID, and restricts results to events the caller can access (`UserModAccess.LoadEventVisibilityFilterAsync`; staff see all events). Because the endpoint uses `[AppAuthorization]`, callers can authenticate with either an API key or a session token (see [authentication.md](authentication.md)).

### Subscriptions

[`WebhookSubscriptionsController`](../src/BUTR.Site.NexusMods.Server/Controllers/WebhookSubscriptionsController.cs) (`api/v1/webhook-subscriptions`) lists, creates, updates, and deletes subscriptions, and lists recent deliveries for a subscription (default 50, maximum 200). Each subscription is scoped to one user and one tenant.

Creation validation rules:

- The URL must be an absolute `https` URL, unless `Eventing:AllowInsecureWebhookUrls` is enabled (which also allows `http`).
- A caller-supplied secret must be at least 16 characters. If omitted, `WebhookSecretProtector.GenerateSecret` generates 32 random bytes encoded as Base64Url.
- Every listed event type must appear in `KnownEventTypes`; an empty list subscribes to all types.

Secrets are stored encrypted via ASP.NET Core Data Protection (purpose `BUTR.NexusMods.WebhookSecret.v1`), with keys persisted in the database through `PersistKeysToDbContext<BaseAppDbContext>` in `Program.cs`. The plaintext secret is returned only once in the creation response.

### Delivery request

[`DeliverPendingWebhooksCommandHandler`](../src/BUTR.Site.NexusMods.Application/Eventing/Commands/DeliverPendingWebhooks/DeliverPendingWebhooksCommandHandler.cs) constructs the JSON envelope:

```json
{ "id": "<event id>", "type": "crash_report.created", "tenant": 1, "occurredAt": "<ISO instant>", "data": { } }
```

[`WebhookDeliveryClient`](../src/BUTR.Site.NexusMods.Application/Eventing/Services/WebhookDeliveryClient.cs) POSTs the payload with headers from [`WebhookHeaders`](../src/BUTR.Site.NexusMods.Application/Eventing/WebhookHeaders.cs):

| Header | Value |
|---|---|
| `X-BUTR-Event` | Event type |
| `X-BUTR-Event-Id` | Event ID |
| `X-BUTR-Delivery` | Delivery ID (stable across retries) |
| `X-BUTR-Timestamp` | Unix seconds at send time |
| `X-BUTR-Signature-256` | `sha256=` followed by the lowercase hex HMAC-SHA256 |

[`WebhookSignature.Compute`](../src/BUTR.Site.NexusMods.Application/Eventing/WebhookSignature.cs) signs `<timestamp>.<body>` using the subscription secret. Receivers verify authenticity by recomputing the HMAC over the same string and comparing it against `X-BUTR-Signature-256` (see [WebhookSignatureTests](../src/BUTR.Site.NexusMods.Server.Tests/Eventing/WebhookSignatureTests.cs) for test vectors).

Any 2xx HTTP status counts as success; any other status, network exception, or the 10-second client timeout counts as a failure.

### Protection against internal targets

[`Registrations.cs`](../src/BUTR.Site.NexusMods.Application/Registrations.cs) configures the webhook `HttpClient` with a dedicated `SocketsHttpHandler`:

- Automatic redirects are disabled.
- `ConnectCallback` resolves DNS directly and filters out every IP blocked by [`PrivateNetworkGuard`](../src/BUTR.Site.NexusMods.Application/Eventing/PrivateNetworkGuard.cs): loopback, private IPv4 ranges, link-local (including the cloud metadata address), CGNAT `100.64.0.0/10`, `0.0.0.0/8`, IPv6 link-local, site-local, and unique-local ranges, and IPv4-mapped forms of all of them.
- If no allowed address remains, the connection fails with `"Webhook target resolves to a disallowed address."`

Running the check at connect time prevents DNS rebinding attacks where a record changes to an internal IP after subscription validation. Enabling `AllowInsecureWebhookUrls` disables this filter as well.

### Failures and auto-disable

For each due delivery, the delivery handler updates the delivery and subscription state as follows:

| Condition | Delivery | Subscription |
|---|---|---|
| Subscription disabled | `Dead` ("Subscription disabled.") | No change |
| Secret cannot be decrypted | `Dead` | `RecordFailure` |
| 2xx response | `Sent` | `RecordSuccess` resets the failure count |
| Other result | `Fail` with backoff | `RecordFailure` only when the delivery transitions to `Dead` |

`ConsecutiveFailures` tracks dead deliveries rather than individual failed attempts. Once it reaches `AutoDisableThreshold` (default 10), the subscription disables itself and raises `WebhookAutoDisabledEvent`, which enqueues a `WebhookDisabled` notification for the owner. Re-enabling the subscription through `Update` resets `ConsecutiveFailures`.

### Eventing options

The `Eventing` configuration section binds to [`EventingOptions`](../src/BUTR.Site.NexusMods.Application/Eventing/Options/EventingOptions.cs) and is validated at startup by `EventingOptionsValidator`:

| Option | Default | Purpose |
|---|---|---|
| `AllowInsecureWebhookUrls` | `false` | Allow `http` URLs and private/internal IP addresses |
| `DeliveryBatchSize` | 100 | Maximum webhook deliveries processed per run |
| `MaxDeliveryAttempts` | 8 | Attempts before a webhook delivery is marked `Dead` |
| `AutoDisableThreshold` | 10 | Consecutive dead deliveries before auto-disabling a subscription |
| `SucceededRetentionDays` | 7 | Retention period for `Sent` deliveries |
| `DeadRetentionDays` | 30 | Retention period for `Dead` deliveries |
| `EventRetentionDays` | 30 | Retention period for event log rows |

## Notifications

Notifications deliver short messages to individual users over email, Discord, or both. The implementation lives in [Application/Notifications](../src/BUTR.Site.NexusMods.Application/Notifications).

### Notification types and sources

| `NotificationType` | Source | Default channels |
|---|---|---|
| `NewCrashReport` | `CrashReportEventLogEventHandler` (for owners of involved modules) | None |
| `NewCrashReportFingerprint` | `CrashReportEventLogEventHandler` (first report for a fingerprint) | None |
| `IntegrationLinked` | `IntegrationNotificationEventHandler` | Email |
| `IntegrationUnlinked` | `IntegrationNotificationEventHandler` (for both removed and detached integrations) | Email |
| `IntegrationNeedsReauth` | `IntegrationNotificationEventHandler` (from the integration health sweep) | Email |
| `RoleGranted` | `RoleGrantedEventHandler` | Email |
| `WebhookDisabled` | `WebhookAutoDisabledEventHandler` | Email |
| `ModuleIdDistributedByAnotherAuthor` | [`ModuleDistributionNotifier`](../src/BUTR.Site.NexusMods.Application/Notifications/Services/ModuleDistributionNotifier.cs), during Nexus Mods and Steam Workshop processing | Email |

Default channels are defined in [`NotificationDefaults`](../src/BUTR.Site.NexusMods.Domain/Enums/NotificationDefaults.cs); crash report notifications are disabled until a user opts in.

`ModuleDistributionNotifier` is the only notification source that is not a domain event handler. `ModProcessing.NotifyNewExposuresAsync` invokes it inside the mod-processing unit of write whenever a listing exposes module IDs for the first time, notifying users linked to those modules and owners of other listings containing them while excluding owners of the scanned listing (see [mods-and-providers.md](mods-and-providers.md)).

### Enqueuing and user preferences

[`NotificationService.EnqueueAsync`](../src/BUTR.Site.NexusMods.Application/Notifications/Services/NotificationService.cs) writes through the caller's unit of write so notification rows commit atomically with the triggering change. For each distinct recipient, it looks up stored channel preferences for the notification type (falling back to `NotificationDefaults`) and inserts one `NotificationDeliveryEntity` per enabled channel, with `Channel` always holding a single channel rather than a bitmask.

Users manage preferences through [`NotificationsController`](../src/BUTR.Site.NexusMods.Server/Controllers/NotificationsController.cs) at `api/v1/user/notifications`. In a single transaction, `UpdateNotificationPreferencesCommandHandler`:

- Upserts a `UserNotificationPreferenceEntity` (`user.notification_preference`) per notification type with `Email` and `Discord` flags.
- Sets the user's Discord delivery mode: `DirectMessage` (sent through the bot) or `Webhook` (posted to a user-supplied Discord webhook URL).

Validation restricts Discord webhook URLs to `https` URLs on `discord.com` or `discordapp.com` with `/webhooks/` in the path.

### Channels and delivery

Each channel implements [`INotificationChannelSender`](../src/BUTR.Site.NexusMods.Application/Notifications/Services/INotificationChannelSender.cs), registers via `[ScopedService<INotificationChannelSender>]`, and returns a [`NotificationSendResult`](../src/BUTR.Site.NexusMods.Application/Notifications/Services/NotificationSendResult.cs). The delivery command selects the sender matching the row's `Channel` property:

| Sender | Returns `Unavailable` when | Sends via |
|---|---|---|
| [EmailNotificationChannelSender](../src/BUTR.Site.NexusMods.Application/Notifications/Channels/EmailNotificationChannelSender.cs) | User has no email or email is unconfirmed | `IEmailSender.SendNotificationAsync` |
| [DiscordNotificationChannelSender](../src/BUTR.Site.NexusMods.Application/Notifications/Channels/DiscordNotificationChannelSender.cs) | Webhook mode has no URL, or direct-message mode has no linked Discord integration | `IDiscordClient.SendWebhookMessageAsync` or `SendDirectMessageAsync` |

Because Discord rejects messages over 2000 characters, `BuildContent` truncates from the end and appends an ellipsis. Crash report notifications place the report link ahead of the exception text so the link is preserved when truncation occurs.

[`DeliverPendingNotificationsCommandHandler`](../src/BUTR.Site.NexusMods.Application/Notifications/Commands/DeliverPendingNotifications/DeliverPendingNotificationsCommandHandler.cs) processes up to 100 due rows per run. Senders catch and log their own exceptions and return `Failed`, and the handler maps outcomes as follows:

| Result | Row status |
|---|---|
| `Sent` | `Sent` |
| `Unavailable` | `Dead` (retrying cannot resolve missing channel setup) |
| `Failed` | `Fail` with backoff |
| User missing or no registered sender for the channel | `Dead` |

## Email confirmations and templates

### Email confirmation outbox

Neither `EmailConfirmationRequestedEvent` nor [`EmailConfirmationDeliveryEntity`](../src/BUTR.Site.NexusMods.Domain/Entities/EmailConfirmationDeliveryEntity.cs) stores an email address or confirmation token; both carry only the user ID. At delivery time, [`DeliverPendingEmailConfirmationsCommandHandler`](../src/BUTR.Site.NexusMods.Application/AppUser/Commands/DeliverPendingEmailConfirmations/DeliverPendingEmailConfirmationsCommandHandler.cs) loads the user's current state:

- It groups due rows by user and sends a single email per user containing the latest confirmation link.
- It marks rows `Dead` if the user no longer exists or `HasPendingEmailConfirmation` is false (already confirmed, cleared, or expired).

Reading the current user state at send time ensures superseded requests never deliver stale links.

### Email templates

[`SmtpEmailSender`](../src/BUTR.Site.NexusMods.Application/Shared/Services/SmtpEmailSender.cs) sends messages through MailKit with both HTML and plain-text parts. [`MjmlEmailTemplateRenderer`](../src/BUTR.Site.NexusMods.Application/Shared/Services/MjmlEmailTemplateRenderer.cs) renders the HTML body by evaluating a Fluid template and compiling the resulting MJML to HTML. Templates are embedded resources in [Shared/Services/EmailTemplates](../src/BUTR.Site.NexusMods.Application/Shared/Services/EmailTemplates): `ConfirmEmail.mjml`, `Notification.mjml`, and `TestEmail.mjml`.

## Incoming webhooks

GitHub is the only incoming webhook source. [`GitHubWebhookController`](../src/BUTR.Site.NexusMods.Server/Controllers/GitHubWebhookController.cs) accepts anonymous, tenantless requests at `POST api/v1/github/webhook` and validates them in order:

1. If `GitHub:WebhookSecret` is not configured, returns 404 (feature disabled).
2. Reads the raw request body and verifies `X-Hub-Signature-256` with [`GitHubWebhookSignature`](../src/BUTR.Site.NexusMods.Application/GitHub/GitHubWebhookSignature.cs) using a constant-time HMAC-SHA256 comparison (`HmacSha256Signature.Verify`). Invalid signatures return 401.
3. Events other than `pull_request`, malformed JSON payloads, and unmerged pull requests return 200 so GitHub does not redeliver them.
4. A missing or empty `X-GitHub-Delivery` header returns 400 because the delivery ID keys the inbox row.

Because GitHub does not automatically retry failed webhook deliveries, `ReceiveGitHubMergedPullRequestWebhookCommandHandler` persists a `GitHubWebhookEventEntity` row in `github.webhook_event` before processing begins. It skips deliveries already marked `Processed`, otherwise processes the pull request and marks the row `Processed` or `Failed`. `GitHubWebhookEventSweepJob` retries rows that are not `Processed` and have fewer than 5 attempts.

Processing scans the pull request for a closing keyword (`fix`, `close`, or `resolve`) followed by `fp:<fingerprint>` and resolves the matching crash report group. `GitHubMergedPullRequestReconciliationJob` catches missed webhooks once daily (see [crash-reports.md](crash-reports.md) for full details).

## Quartz jobs

### Registration

All jobs are registered in the `AddQuartz` block of [Program.cs](../src/BUTR.Site.NexusMods.Server/Program.cs) using helpers in [QuartzConfigurationExtensions](../src/BUTR.Site.NexusMods.Server/Extensions/QuartzConfigurationExtensions.cs):

| Helper | Instances | Trigger |
|---|---|---|
| `AddJob<T>(cron)` | One per tenant in `TenantId.Values` | Cron |
| `AddGlobalJob<T>(cron)` | One, under `TenantId.None` | Cron |
| `AddJob<T>()` | One per tenant | Idle (manual execution only) |
| `AddGlobalJob<T>()` | One, global | Idle |
| `AddJobAtStartup<T>()` | One per tenant | Starts immediately |
| `AddGlobalJobAtStartup<T>()` | One, global | Starts immediately |

Each job key uses the class name as its name and the numeric tenant ID as its group (`0` for the global group). Jobs retrieve their tenant via `context.GetTenant()` and open a scoped service provider with `WithTenant(...)`. Idle triggers are scheduled at `DateTimeOffset.MaxValue` so they never fire automatically.

In `DEBUG` builds, all cron and startup triggers are also parked at `DateTimeOffset.MaxValue` so background schedules do not run automatically during local development. Delivery jobs still fire when requested by `QuartzDeliveryTrigger`, and any job can be triggered manually.

`AddQuartzHostedService` sets `WaitForJobsToComplete = true` (waiting for in-flight jobs on shutdown) and `AwaitApplicationStarted = false` (allowing the scheduler to start before the web host finishes startup). No persistent job store is configured, so Quartz runs in memory: manual and delivery triggers do not survive restarts, while static schedules are reconstructed from `Program.cs` on startup.

### Writing a job

Every job follows the same structure:

1. Decorate the class with `[DisallowConcurrentExecution]`.
2. Link `context.CancellationToken` with a timeout `CancellationTokenSource` when the job has a timeout.
3. Create an async DI scope for the job's tenant.
4. Dispatch a command through `ICommandDispatcher`.
5. On a failed `Result`, call `context.TrySetFailure(result, "<operation>")` and return.
6. Otherwise, assign a short summary to `context.Result` and call `context.SetIsSuccess(true)`.

Both `Result` and the success flag are captured in the execution log (see [Execution history](#execution-history)). Register the new job in `Program.cs` using one of the helpers above.

### Job inventory

All cron schedules run in UTC and are built from local helpers in `Program.cs`: every minute (`0 * * * * ?`), hourly (`0 0 * * * ?`), daily (`0 0 <h> ? * *`), and monthly (`0 0 <h> 1 * ? *`).

| Job | Scope | Schedule | Command | Behavior | Timeout |
|---|---|---|---|---|---|
| `WebhookDeliveryJob` | Tenant | Every minute and after commit | `DeliverPendingWebhooksCommand` | Sends due webhook deliveries | 5 min |
| `NotificationDeliveryJob` | Global | Every minute and after commit | `DeliverPendingNotificationsCommand` | Sends due notifications | 5 min |
| `EmailConfirmationDeliveryJob` | Global | Every minute and after commit | `DeliverPendingEmailConfirmationsCommand` | Sends due confirmation emails | 5 min |
| `CrashReportProcessorJob` | Tenant | Hourly | `ProcessCrashReportsCommand` | Ingests new crash reports | 100 min |
| `AutocompleteProcessorProcessorJob` | Tenant | Hourly | Six `Update...Command`s | Refreshes autocomplete values (game versions, module IDs, module versions, ID/version pairs, exception types, linked module IDs); one failure does not skip the rest | 10 min |
| `TopExceptionsTypesAnalyzerProcessorJob` | Tenant | Hourly | `UpdateTopExceptionsTypesCommand` | Updates top exception type rows | 10 min |
| `CrashReportAnalyzerProcessorJob` | Tenant | Hourly | `UpdateInvolvedModulesCommand` | Updates involved-module statistics | 10 min |
| `CrashReportsPerDayAnalyzerJob` | Tenant | Daily 00:00 | `UpdateCrashReportsPerDayCommand` per day | Recomputes each day from the last stored day (initially from 2022-07-05); stops at the first failed day | None |
| `CrashReportSearchReconciliationJob` | Tenant | Daily 00:00 | `ReconcileCrashReportSearchCommand` | Backfills missing crash report search rows and repairs the grouped rollup | 6 h |
| `QuartzLogHistoryManagerExecutionLogsJob` | Tenant | Daily 00:00 | None (deletes directly) | Deletes this tenant's execution log rows older than 30 days | None |
| `NexusModsModFileUpdatesProcessorJob` | Tenant | Daily 00:00 | `ProcessUpdatedModsCommand` | Processes Nexus Mods mods with a file upload in the last week; deferred files do not fail the run | 6 h |
| `SteamWorkshopItemUpdatesProcessorJob` | Tenant | Daily 00:00 | `ProcessUpdatedSteamWorkshopItemsCommand` | Processes updated Steam Workshop items | 6 h |
| `EventingCleanupJob` | Tenant | Daily 01:00 | `CleanupEventingCommand` | Applies eventing retention rules | 30 min |
| `GitHubMergedPullRequestReconciliationJob` | Global | Daily 02:00 | `ReconcileGitHubMergedPullRequestsCommand` | Resolves crash report groups from merged pull requests missed by the webhook | None |
| `IntegrationHealthJob` | Global | Daily 03:00 | `ValidateIntegrationsCommand` | Validates stored integration credentials not checked in the last 23 hours | None |
| `CrashReportsPerMonthAnalyzerJob` | Tenant | 1st of month 00:00 | `UpdateCrashReportsPerMonthCommand` per month | Recomputes each month from the last stored month (initially from 2022-07) | None |
| `SteamWorkshopItemProcessorJob` | Tenant | 1st of month 06:00 | `ProcessSteamWorkshopItemsCommand` | Full Steam Workshop pass | 6 h |
| `NexusModsModFileProcessorJob` | Tenant | 1st of month 06:00 | `ProcessModsCommand` | Full Nexus Mods file pass | 1 day |
| `NexusModsModFileSampleProcessorJob` | Tenant | Manual | `ProcessModsSampleCommand(10)` | Processes a sample of 10 mods | 1 h |
| `SteamWorkshopItemSampleProcessorJob` | Tenant | Manual | `ProcessSteamWorkshopItemsSampleCommand(10)` | Processes a sample of 10 items | 1 h |
| `SteamWorkshopItemReprocessorJob` | Tenant | Manual | `ReprocessSteamWorkshopItemsCommand` | Reprocesses all Steam Workshop items with `force: true` | 6 h |
| `GitHubWebhookEventSweepJob` | Global | Once at startup | `SweepGitHubWebhookEventsCommand` | Retries failed or interrupted GitHub inbox rows, up to 500 per run | None |
| `CrashReportAllProcessorJob` | Not registered | None | `ProcessAllCrashReportsCommand` | Class exists in the codebase but is not registered in `Program.cs` | 1 day |

"None" in the timeout column indicates the job relies solely on the Quartz cancellation token. See [crash-reports.md](crash-reports.md) and [mods-and-providers.md](mods-and-providers.md) for details on the underlying commands.

### Concurrency

Every job class except `QuartzLogHistoryManagerExecutionLogsJob` carries `[DisallowConcurrentExecution]`, which Quartz enforces per job key. Two runs of the same job never overlap for the same tenant (a trigger firing mid-run waits until the current run completes), while different tenants can run the same job concurrently. Because Quartz uses the in-memory store, this lock applies only within a single process.

### Manual job control

[`QuartzController`](../src/BUTR.Site.NexusMods.Server/Controllers/QuartzController.cs) backs the admin Quartz screen ([frontend.md](frontend.md)). It requires the `Administrator` role, a tenant (`[TenantRequired]`), and a session token (`[AppBearerOnlyAuthorization]` rejects API keys).

| Endpoint | Action |
|---|---|
| `GET api/v1/quartz/Jobs` | Lists jobs in the current tenant group with cron, last run, next run, and state (`Running`, `Paused`, or `Idle`) |
| `POST api/v1/quartz/Jobs/Pause?jobId=` | Pauses the job |
| `POST api/v1/quartz/Jobs/Resume?jobId=` | Resumes the job |
| `POST api/v1/quartz/Triggers?jobId=` | Schedules an immediate one-time trigger |

`jobId` is the job class name. The controller searches the tenant group first; only super administrators can view or control jobs in the global group. Manual triggers are named `Manual:<jobId>:<userId>:<guid>` so the execution log records who initiated the run. Last-run timestamps come from `GetJobsLastRunQuery`, which queries the execution log for both the tenant and the global group.

### Execution history

Quartz does not persist execution history in this configuration, so the server captures it through an asynchronous logging pipeline:

1. [`QuartzEventProviderService`](../src/BUTR.Site.NexusMods.Server/Services/QuartzEventProviderService.cs) is a singleton job and trigger listener that forwards Quartz callbacks as .NET events without vetoing jobs.
2. [`QuartzListenerBackgroundService`](../src/BUTR.Site.NexusMods.Server/BackgroundServices/QuartzListenerBackgroundService.cs) subscribes to `OnJobToBeExecuted`, `OnJobWasExecuted`, and `OnJobExecutionVetoed`.
3. Each callback constructs a `QuartzExecutionLogEntity` and enqueues an upsert into a bounded channel of 1024 items. If the channel is full, the entry is dropped with a warning rather than throwing into the Quartz listener pipeline.
4. A single background consumer reads batches of up to 50 items and upserts each entry in its own transaction so one failed write does not discard the rest of the batch.

Upserts are keyed by run instance ID, job, trigger, and fire time, allowing the start and completion callbacks for a single run to share one row in `quartz.quartz_log`. Each row records success, exception, and vetoed flags, error message, `Result` (truncated to 8000 characters), return code, run duration, refire count, and machine name.

[`QuartzJobController`](../src/BUTR.Site.NexusMods.Server/Controllers/QuartzJobController.cs) exposes execution history to administrators:

- `GET api/v1/quartz-job/paginated` returns paginated log rows for the current tenant.
- `DELETE api/v1/quartz-job?jobId=` deletes a single log row (`RemoveJobCommand` matches `JobId` against `LogId`, so the query parameter is a log row ID, not a job name).

## Hosted services

Classes marked with `[HostedService]` are registered via the source generator in [BUTR.Site.NexusMods.DependencyInjection.Analyzer](../src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/SourceGenerator.cs), which emits `services.AddHostedService<T>()`.

| Service | Registered by | Behavior |
|---|---|---|
| [QuartzListenerBackgroundService](../src/BUTR.Site.NexusMods.Server/BackgroundServices/QuartzListenerBackgroundService.cs) | `[HostedService]` | Persists the Quartz execution log |
| [DiscordLinkedRolesService](../src/BUTR.Site.NexusMods.Server/BackgroundServices/DiscordLinkedRolesService.cs) | `[HostedService]` | Runs once at startup to send `SetDiscordGlobalMetadataCommand`, updating Discord role-connection metadata and logging errors on failure |
| Quartz scheduler | `AddQuartzHostedService` in `Program.cs` | Runs all scheduled, startup, and triggered jobs |

No other class in `src/` implements `IHostedService` or derives from `BackgroundService`. [`CrashReportBatchedHandler`](../src/BUTR.Site.NexusMods.Application/CrashReport/Services/CrashReportBatchedHandler.cs) is a scoped service invoked by `CrashReportProcessorJob` via `ProcessCrashReportsCommand`, not a hosted service (see [crash-reports.md](crash-reports.md)).

## Known gaps

- `CrashReportAllProcessorJob` exists in the codebase but is not registered, so it cannot be scheduled or triggered from the admin screen.
- `ModRenamedEvent`, `ModsMergedEvent`, `ModListingSplitEvent`, and `ModProviderUserRenamedEvent` are raised by entities but have no handlers.
- `QuartzLogHistoryManagerExecutionLogsJob` runs only for tenants in `TenantId.Values`, which excludes `TenantId.None`. As a result, execution log rows for global jobs are never pruned; `NotificationDeliveryJob` and `EmailConfirmationDeliveryJob` alone add two rows every minute.
- `GetJobsPaginatedQuery` returns only rows for the current tenant, so the execution history screen never displays runs of global jobs.
- `GitHubWebhookEventSweepJob` runs only once at startup, leaving failed GitHub inbox rows to wait for the next restart, a manual trigger, or the daily reconciliation. No job prunes old `github.webhook_event` rows.
