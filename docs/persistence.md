# Persistence layer

All PostgreSQL access goes through a unit of work that tracks entity changes and the domain events those entities raise. Saving runs event handlers in two phases:

- Before-commit handlers run inside the open database transaction.
- After-commit handlers run once `COMMIT` succeeds.

Work that must survive a process crash belongs before commit, either as a derived database row or as an outbox row delivered by a Quartz job (webhooks, Discord messages, notification emails, and confirmation emails). Inserting an outbox row triggers its delivery job immediately after commit, while a recurring schedule handles retries and recovery.

## Contents

- [Architecture overview](#architecture-overview)
- [Reads and tenant scoping](#reads-and-tenant-scoping)
- [Writes](#writes)
- [Domain events and the write lifecycle](#domain-events-and-the-write-lifecycle)
- [The outbox pattern and reconciliation](#the-outbox-pattern-and-reconciliation)
- [End-to-end example: crash report import](#end-to-end-example-crash-report-import)
- [Guarantees and trade-offs](#guarantees-and-trade-offs)
- [Recipes](#recipes)
- [Rules and pitfalls](#rules-and-pitfalls)

## Architecture overview

Persistence spans three projects plus the Quartz background jobs: `Domain` defines the entities, domain events, and unit-of-work interfaces; `Server.Persistence` implements those interfaces on EF Core with separate read and write contexts; and `Application` dispatches harvested events in two phases. Quartz jobs deliver outbox rows (triggered immediately after commit, with a one-minute schedule as fallback) and run periodic maintenance such as search reconciliation.

```mermaid
flowchart LR
    subgraph App["Application"]
        CH["Command handler or job"]
        EP["EventPublisher"]
        TH["Before-commit handlers<br/>IBeforeCommitAppEventHandler"]
        AH["After-commit handlers<br/>IAfterCommitAppEventHandler"]
    end

    subgraph Persistence["Server.Persistence"]
        F["UnitOfWorkFactory"]
        UR["UnitOfRead<br/>AppDbContextRead, no tracking"]
        UW["UnitOfWrite<br/>AppDbContextWrite, tracking"]
    end

    DB[("PostgreSQL")]

    subgraph Delivery["Quartz delivery jobs"]
        WJ["WebhookDeliveryJob"]
        NJ["NotificationDeliveryJob"]
        CJ["EmailConfirmationDeliveryJob"]
    end

    RJ["CrashReportSearchReconciliationJob<br/>(nightly Quartz job)"]

    CH --> F
    F --> UR
    F --> UW
    UR --> DB
    UW --> DB
    UW -- "domain events" --> EP
    EP -- "before commit" --> TH
    EP -- "after commit" --> AH
    TH -- "writes through the same unit" --> UW
    AH -- "DeliveryQueuedEvent starts a run" --> Delivery
    WJ --> DB
    NJ --> DB
    CJ --> DB
    RJ --> DB
    WJ --> W["Webhook receivers"]
    NJ --> N["Discord and email"]
    CJ --> N
```

| Type | Project | Role |
| --- | --- | --- |
| `IUnitOfWorkFactory` / `UnitOfWorkFactory` | Domain / Server.Persistence | Creates read and write units for the current or an explicit tenant |
| `IQueryContext` | Domain | Shared query interface (`Query<TEntity>()`) implemented by both read and write units |
| `IUnitOfRead` / `UnitOfRead` | Domain / Server.Persistence | Read-only queries without change tracking |
| `IUnitOfWrite` / `UnitOfWrite` | Domain / Server.Persistence | Entity writes, transactions, and domain event harvesting and dispatch |
| `IEntityWithEvents` / `EntityWithEvents` | Domain | Base contract for entities that raise domain events |
| `IRequiresBuildingBlocks` | Domain | Contract for entities whose foreign keys require shared reference rows to exist first |
| `IEventPublisher` / `EventPublisher` | Domain / Application | Dispatches harvested events to before-commit and after-commit handlers |
| `IBeforeCommitAppEventHandler<T>` | Application | Runs inside the writer's transaction, before commit |
| `IAfterCommitAppEventHandler<T>` | Application | Runs after commit, outside any transaction |

## Reads and tenant scoping

Use `IUnitOfRead` when an operation only queries data:

```csharp
await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();
var mods = await unitOfRead.Query<ModEntity>().Where(...).ToListAsync(ct);
```

`AppDbContextRead` uses `NoTrackingWithIdentityResolution` and throws if code calls `SaveChanges`. Shared read helpers (such as `UserModAccess.UsersSeeingModules`) accept `IQueryContext` rather than `IUnitOfRead`, so callers can pass either a read unit or an active write unit.

### Tenant scoping

Every tenant-scoped entity has an EF Core global query filter: `CurrentTenant == TenantId.None || TenantId == CurrentTenant`. Creating a read or write unit captures the current tenant from `ITenantContextAccessor`.

The parameterless `CreateUnitOfRead()` and `CreateUnitOfWrite()` methods throw if no tenant is set (`TenantId.Error`). Passing an explicit tenant to `CreateUnitOfRead(tenant)` or `CreateUnitOfWrite(tenant)` scopes only that unit and leaves the ambient tenant on `ITenantContextAccessor` unchanged, so subsequent code keeps its original tenant filters. Global jobs pass `TenantId.None` to bypass the tenant filter.

## Writes

Multi-step writes run inside `ExecuteInTransactionAsync` on an `IUnitOfWrite`:

```csharp
await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
{
    unitOfWrite.Add(entity);
    await unitOfWrite.AddOrIgnoreRangeAsync(rows, ct2);
    await unitOfWrite.SaveChangesAsync(ct2);
}, ct);
```

For single-save operations, call `SaveChangesAsync` directly; it opens a transaction and runs the same pipeline.

| Operation | When it reaches PostgreSQL | Domain events |
| --- | --- | --- |
| `Add`, `AddRange`, `Remove`, changes to tracked entities | Next `SaveChangesAsync` | Harvested from all tracked entities at save time |
| `AddOrIgnoreAsync`, `AddOrIgnoreRangeAsync` | Queued and flushed on the next save, upsert, `RemoveWhereAsync`, or transaction end | Kept only for rows the database actually inserted |
| `UpsertAsync`, `AddOrUpdateAsync` | Immediately (pending insert-or-ignore batches flush first) | Always harvested, since the row is written in both insert and update cases |
| `RemoveWhereAsync` | Immediately through `ExecuteDelete` | None |
| `SaveChangesAsync` | Immediately inside an existing transaction; otherwise starts and commits its own transaction | Dispatched to before-commit handlers before `COMMIT` and to after-commit handlers after it |

After `UpsertAsync` or `AddOrUpdateAsync`, the unit tracks the entity as `Unchanged`. If the change tracker already holds a different instance with the same key, the unit detaches the old instance first to avoid an identity conflict.

### Inside `SaveChangesAsync`

Each `WriteChangesAsync` pass executes four steps:

1. Flush queued insert-or-ignore batches. For each batch:
   1. Provision required building blocks using insert-or-ignore without events.
   2. Run `INSERT ... ON CONFLICT DO NOTHING`, adding `RETURNING` if any entity carries events.
   3. Discard events for rows not returned by the statement.
2. Provision building blocks for tracked entities in the `Added` state.
3. Harvest domain events from every tracked entity.
4. Call `DbContext.SaveChangesAsync`.

### Insert-or-ignore and duplicate events

Inserting an existing row with insert-or-ignore must not emit a duplicate "created" event. When at least one entity in a queued batch carries domain events, the flush appends a `RETURNING` clause and compares the returned primary keys against the batch. Only entities whose keys come back keep their events; skipped rows drop theirs, and if the same key appears multiple times in one batch, its events are raised once.

For example, if a batch contains records A, B, and C (each carrying a `Created` event) and B already exists in the table, `INSERT ... ON CONFLICT DO NOTHING RETURNING *` returns only A and C. The events for A and C enter the queues, while B's event is discarded.

### Building blocks

Some entities hold foreign keys to shared reference rows (such as a module, a mod, or an exception type) that may not exist yet. Rather than requiring every use case to check for those rows manually, the entity implements `IRequiresBuildingBlocks` and lists its dependencies in `CollectRequiredBuildingBlocks`.

Before `UnitOfWrite` writes the parent entity, it recursively inserts the required building blocks using insert-or-ignore. Because building blocks never raise domain events, their batches skip `RETURNING`.

## Domain events and the write lifecycle

Entities inherit from `EntityWithEvents` (or implement `IEntityWithEvents`) and record domain events with `AddDomainEvent`, typically inside a factory method:

```csharp
public static CrashReportEntity Create(...)
{
    var entity = new CrashReportEntity { ... };
    entity.AddDomainEvent(new CrashReportCreatedEvent(entity));
    return entity;
}
```

When `UnitOfWrite` writes an entity, it harvests any pending events by copying them off the entity, clearing the entity's list, and recording each event's source entity until the transaction commits. Every harvested event goes into two collections:

- A before-commit queue, drained before `COMMIT`.
- An after-commit list, published after `COMMIT` succeeds.

During each before-commit handler call, `EventPublisher` attaches the writer's unit so handlers can access it via `evt.GetUnitOfWrite()`. After-commit handlers receive no unit; calling `GetUnitOfWrite()` there, or anywhere outside a before-commit dispatch, throws.

### Transaction lifecycle

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant U as UnitOfWrite
    participant DB as PostgreSQL
    participant P as EventPublisher
    participant T as Before-commit handlers
    participant A as After-commit handlers

    C->>U: ExecuteInTransactionAsync(operation)
    U->>DB: BEGIN
    U->>C: operation(ct)
    C->>U: Add, AddOrIgnore, Upsert, SaveChangesAsync
    U->>DB: INSERT, UPDATE, ON CONFLICT ... RETURNING
    Note over U: Events harvested from<br/>the entities just written
    U->>DB: flush remaining insert-or-ignore batches
    loop Until no new events, at most 16 rounds
        U->>P: PublishBeforeCommitAsync(events, this)
        P->>T: Handle(evt), evt.GetUnitOfWrite() is U
        T->>U: add derived rows and outbox rows
        U->>DB: write them, which may raise more events
    end
    U->>DB: COMMIT
    U->>P: PublishAfterCommitAsync(events)
    P->>A: Handle(evt), no transaction, failures logged
```

Before-commit handlers run in a loop because a handler can write new entities that raise additional events. After each round, `UnitOfWrite` writes those changes and checks for newly harvested events, stopping once a round produces none. Entering a 17th round throws to roll back the transaction and catch accidental handler cycles.

A before-commit handler can also call `SaveChangesAsync` directly when a subsequent query in the same transaction needs to see earlier writes. `CrashReportEventLogEventHandler` relies on this, flushing pending writes before checking whether a crash fingerprint is new.

Once `COMMIT` completes, after-commit handlers run outside any transaction and without a unit of write. Any handler that needs to write must open its own unit through `IUnitOfWorkFactory`, which dispatches its own events. `EventPublisher` logs handler exceptions without rethrowing, so a failed handler neither blocks other handlers nor fails a caller whose data is already committed.

### Before-commit vs. after-commit handlers

| Behavior | `IBeforeCommitAppEventHandler<T>` | `IAfterCommitAppEventHandler<T>` |
| --- | --- | --- |
| Execution timing | Inside the writer's transaction, before commit | After commit, outside any transaction |
| DI registration | `[ScopedService<IBeforeCommitAppEventHandler<TEvent>>]` | `[ScopedService<IAfterCommitAppEventHandler<TEvent>>]` |
| Unit of write | The writer's, through `evt.GetUnitOfWrite()` | None |
| If a handler throws | Rolls back the triggering write | Logged by the publisher; the write stays committed and the caller does not see the exception |
| Crash safety | Commits or rolls back atomically with the write | Best effort; does not run if the process exits between commit and handler invocation |
| Allowed work | Database writes only (derived rows, event log, outbox rows) | Effects that must follow the commit and can tolerate an occasional miss, such as cache invalidation |
| Not allowed | HTTP calls, emails, cache resets, or anything visible outside PostgreSQL | Side effects requiring a delivery guarantee (write an outbox row before commit instead) |

Choose the handler type by its effect:

- If a handler only writes to PostgreSQL, run it before commit.
- If an external side effect must happen after the write commits, write an outbox row before commit and let a background job make the external call.
- Use an after-commit handler only for effects that must see the committed state and can tolerate an occasional miss on a crash.

#### Registered before-commit handlers

| Handler | Event | Writes |
| --- | --- | --- |
| `CrashReportCreatedEventHandler` | `CrashReportCreatedEvent` | `crash_report_search` rows and merges `crash_report_group_search` |
| `CrashReportEventLogEventHandler` | `CrashReportCreatedEvent` | `event_log`, `webhook_delivery`, `notification_delivery` |
| `RoleGrantedEventHandler` | `RoleGrantedEvent` | `notification_delivery` |
| `WebhookAutoDisabledEventHandler` | `WebhookAutoDisabledEvent` | `notification_delivery` |
| `IntegrationNotificationEventHandler` | Integration linked, detached, removed, or needs reauth | `notification_delivery`, and stamps the reauth alert as sent |
| `EmailConfirmationRequestedEventHandler` | `EmailConfirmationRequestedEvent` | `email_confirmation_delivery` |

#### Registered after-commit handlers

| Handler | Why it runs after commit |
| --- | --- |
| `UserTokenStateChangedEventHandler` | Resets the token cache. A reset before commit would let a concurrent request reload stale data, whereas a missed reset only leaves a short-lived stale entry. |
| `DeliveryQueuedEventHandler` | Starts the delivery job for a new outbox row. Before commit the job cannot see the row, and a missed start only delays delivery until the next scheduled run. |

### Rollback and retries

If an exception is thrown before `COMMIT` (inside the operation delegate, during a batch flush, or inside a before-commit handler), `UnitOfWrite`:

1. Rolls back the transaction.
2. Restores every harvested event onto its original entity instance.
3. Clears both event queues.
4. Drops queued insert-or-ignore batches.
5. Resets the building-block provisioner.
6. Rethrows the exception.

Because harvested events are restored onto their entities, callers can retry with the same instances without losing side effects. The crash-report batch importer relies on this behavior: when a batch insert fails, it retries the same `CrashReportEntity` instances one at a time, and each succeeding report still raises its event to populate the search rows, event log, and notifications.

## The outbox pattern and reconciliation

Outgoing messages follow the transactional outbox pattern rather than being sent directly during a transaction. A before-commit handler inserts a row into an outbox table within the same transaction as the triggering change, and a Quartz job delivers pending rows asynchronously. Because the message and the data change commit atomically, a rolled-back write sends nothing and a committed write never loses its message.

| Outbox table | Written by | Delivered by | Fallback schedule |
| --- | --- | --- | --- |
| `eventing.webhook_delivery` | `CrashReportEventLogEventHandler` (one row per matching subscription) | `WebhookDeliveryJob` -> `DeliverPendingWebhooksCommand` | Every minute, per tenant |
| `user.notification_delivery` | `INotificationService.EnqueueAsync` (one row per user and enabled channel) | `NotificationDeliveryJob` -> `DeliverPendingNotificationsCommand` | Every minute, global (`TenantId.None`) |
| `user.email_confirmation_delivery` | `EmailConfirmationRequestedEventHandler` (one row per confirmation request) | `EmailConfirmationDeliveryJob` -> `DeliverPendingEmailConfirmationsCommand` | Every minute, global (`TenantId.None`) |

```mermaid
stateDiagram-v2
    [*] --> Pending: row added before commit
    Pending --> Sent: delivered
    Pending --> Pending: failed, retry at now + backoff
    Pending --> Dead: attempts used up, or cannot be delivered
    Sent --> [*]: deleted after retention
    Dead --> [*]: deleted after retention
```

Each message type has its own table, backed by an entity derived from the unmapped `OutboxDeliveryEntity` base class. That base class holds the shared delivery state (`Status`, `Attempts`, `NextAttemptAt`, `LastAttemptAt`, `LastError`, and `CreatedAt`) along with the `MarkSent`, `MarkFailed`, and `MarkDead` transitions. Calling `MapDeliveryState()` maps those properties onto each derived table so every table keeps its own primary key, foreign keys, tenant scope, and indexes. All outbox tables share the `DeliveryStatus` enum (`Pending = 1`, `Sent = 2`, `Dead = 3`).

The delivery commands share the helpers in `OutboxDelivery`:

- `Due()` selects pending rows whose `NextAttemptAt` is in the past.
- `Fail()` schedules a retry with backoff (`1m`, `5m`, `15m`, `1h`, `3h`, `6h`, `12h`, `24h`), or marks the row dead on its last attempt.
- `DeleteFinishedAsync()` removes rows older than `OutboxDelivery.Retention` (30 days).
- `TriggerNextBatchAsync()` requests another run after a full batch.

Each command saves the outcome after every send (or per user for email confirmations). The three outboxes differ in retry limits, permanent failure conditions, and retention cleanup:

| Setting | Webhooks | Notifications | Email confirmations |
| --- | --- | --- | --- |
| Batch size | `EventingOptions.DeliveryBatchSize` (default 100) | 100 | 100 |
| Max attempts | `EventingOptions.MaxDeliveryAttempts` (default 8) | 8 attempts | 8 attempts |
| Marked `Dead` immediately when | Subscription is disabled or its secret cannot be decrypted | User is missing, no sender exists for the channel, or the user has not configured that channel (`NotificationSendResult.Unavailable`) | User is gone, the address is already confirmed, or the link has expired (24 hours) |
| Retention cleanup | `EventingCleanupJob` daily at 01:00 UTC (separate retention windows for `Sent`, `Dead`, and `event_log`) | `DeliverPendingNotificationsCommand` deletes finished rows older than 30 days | `DeliverPendingEmailConfirmationsCommand` deletes finished rows older than 30 days |

Because each command persists the outcome after sending, delivery is at-least-once: if the process crashes between sending a message and saving its status, the next run sends it again. Webhook payloads include a delivery ID so receivers can deduplicate retries, whereas Discord and email messages carry no deduplication ID.

Two queues have additional queue-specific behavior:

- **Notifications:** Before-commit handlers call `INotificationService.EnqueueAsync(unitOfWrite, userIds, type, message, ct)`. The service reads each user's preferences through the supplied unit, falls back to `NotificationDefaults`, and inserts one outbox row per enabled channel so notification rows commit or roll back with the triggering write.
- **Email confirmations:** Outbox rows store neither the email address nor the token. Instead, the delivery command reads the user's current address and token at send time, so superseded or already-confirmed requests send nothing extra and multiple pending requests for the same user collapse into a single email with the latest link. `SendTestEmailCommand` bypasses the outbox and sends directly to give immediate feedback on SMTP settings.

### Post-commit delivery triggers

Each outbox entity's `Create` method calls `OutboxDeliveryEntity.Enqueue`, which raises `DeliveryQueuedEvent(queue, tenant)`. After commit, `DeliveryQueuedEventHandler` asks `IDeliveryTrigger` to start that queue's delivery job so messages typically leave within moments rather than waiting for the next minute boundary. The handler never sends messages itself.

Every outbox row has a single sender, its delivery job, and `[DisallowConcurrentExecution]` prevents overlapping runs within the server process so an immediate trigger and the recurring schedule cannot deliver the same row concurrently.

`QuartzDeliveryTrigger` schedules a one-off trigger for the job while tracking which jobs already have a pending start request, dropping duplicates until the run begins. Clearing that flag in `OnJobToBeExecuted` when the job starts ensures that a row committed during an active run schedules one follow-up run, which Quartz launches once the active run finishes. Whenever a run drains a full batch (100 rows by default), the delivery command calls `OutboxDelivery.TriggerNextBatchAsync` so large bursts drain continuously in bounded batches instead of waiting a minute between batches.

Immediate triggering is best effort: if the scheduler is unavailable or the process exits between the commit and the trigger, the row waits for the job's one-minute fallback schedule, which also handles retries after failed sends. In `DEBUG` builds, cron schedules are parked so only post-commit and follow-up triggers run delivery jobs; a failed row will not retry automatically in `DEBUG` until a job is triggered manually or another row enters the queue.

### Incoming webhooks (inbox) and nightly search reconciliation

Incoming GitHub webhooks use the inbox counterpart of the outbox pattern: the server stores each payload as a `GitHubWebhookEventEntity` row before processing it, and `GitHubWebhookEventSweepJob` runs once at startup to reprocess rows whose handling failed or was interrupted by a restart.

For crash-report search, before-commit handlers keep the search tables in sync with source crash reports during normal operation. `CrashReportSearchReconciliationJob` runs nightly as a safety net against bugs, manual SQL edits, and legacy data by:

- Deleting group rows that have no remaining crash reports.
- Finding groups whose counts, dates, or array columns disagree with their source rows.
- Rebuilding those mismatched groups in chunks of 100, with one transaction per chunk.

## End-to-end example: crash report import

`CrashReportBatchedHandler` imports a batch of crash reports in a single transaction involving building blocks, deduplicated event harvesting, derived search tables, and outbox rows, with delivery jobs running after commit:

```mermaid
sequenceDiagram
    autonumber
    participant J as CrashReportBatchedHandler
    participant U as UnitOfWrite
    participant DB as PostgreSQL
    participant S as CrashReportCreatedEventHandler
    participant L as CrashReportEventLogEventHandler
    participant WJ as WebhookDeliveryJob
    participant NJ as NotificationDeliveryJob

    J->>U: ExecuteInTransactionAsync
    J->>U: AddOrIgnoreRange(crash reports and related rows)
    J->>U: SaveChangesAsync
    U->>DB: provision modules and exception types
    U->>DB: INSERT crash_report ON CONFLICT DO NOTHING RETURNING
    Note over U: CrashReportCreatedEvent kept<br/>only for reports actually inserted
    U->>S: before-commit handler
    S->>DB: crash_report_search rows, merge group rollup
    U->>L: before-commit handler
    L->>DB: flush, then check whether the fingerprint is new
    L->>DB: event_log, webhook_delivery, notification_delivery
    U->>DB: COMMIT
    Note over J,DB: All rows above commit together or not at all
    U-->>WJ: DeliveryQueuedEvent starts a run
    U-->>NJ: DeliveryQueuedEvent starts a run
    WJ->>DB: read pending webhook deliveries
    WJ-->>WJ: POST to subscribers, save status
    NJ->>DB: read pending notifications
    NJ-->>NJ: send Discord and email, save status
```

If the batch transaction throws, `UnitOfWrite` rolls back and restores the events onto the `CrashReportEntity` instances so the handler can retry each report individually without losing search or notification updates.

## Guarantees and trade-offs

The persistence pipeline provides these guarantees:

| Guarantee | Mechanism |
| --- | --- |
| Derived tables match their source rows | Handlers update them before commit, inside the same transaction |
| Existing rows do not re-emit "created" events | Insert-or-ignore keeps events only for the primary keys that `RETURNING` returns |
| Outgoing messages exist only for committed changes | Handlers write outbox rows before commit |
| Outgoing messages keep retrying until delivered or dead | Quartz delivery jobs retry with backoff |
| Outgoing messages usually leave right after commit | `DeliveryQueuedEvent` starts the delivery job; the one-minute schedule covers any missed start |
| A caller can retry a failed write and keep its events | Rollback restores harvested events onto their original entity instances |

Known limitations:

| Limitation | What it means in practice |
| --- | --- |
| Single-instance delivery locking | Quartz runs with an in-memory job store, and `OutboxDelivery.Due()` does not claim rows with `FOR UPDATE SKIP LOCKED`. Running multiple server instances would require clustered Quartz or row-level claims |
| At-least-once delivery (not exactly-once) | A crash after sending a message and before saving its status causes a duplicate send |
| After-commit handlers are best-effort | If the process exits right after `COMMIT`, they do not run; the publisher only logs handler failures |
| No persistent event store or replay | Domain events exist in memory only; durable data must be written to tables before commit |
| In-process event dispatch only | Domain events are not published to external brokers; doing so would require a before-commit handler writing to a general event outbox |

## Recipes

### React to an event with a database write

Register a before-commit handler and write through `evt.GetUnitOfWrite()`:

```csharp
[ScopedService<IBeforeCommitAppEventHandler<ModRenamedEvent>>]
internal sealed class ModRenamedSearchHandler : IBeforeCommitAppEventHandler<ModRenamedEvent>
{
    public async ValueTask Handle(ModRenamedEvent evt, CancellationToken ct)
    {
        var unitOfWrite = evt.GetUnitOfWrite();
        unitOfWrite.Add(...);
        // No SaveChangesAsync needed: the unit writes after each round of handlers.
    }
}
```

### Notify users when something happens

Call `INotificationService.EnqueueAsync(evt.GetUnitOfWrite(), userIds, NotificationType.X, message, ct)` from a before-commit handler. If you add a `NotificationType` enum member, create a migration that updates the enum check constraint in the database.

### Add a new kind of outgoing message

1. Add a `DeliveryQueue` member for the new queue.
2. Add an outbox entity that derives from `OutboxDeliveryEntity`. Its `Create` method calls `Enqueue` with the new `DeliveryQueue` member.
3. In the entity configuration, call `MapDeliveryState()` and index `(Status, NextAttemptAt)`.
4. Generate a new EF Core migration.
5. Insert pending rows from a before-commit handler.
6. Implement a delivery command that:
   - Reads rows with `Due()`.
   - Sends each message and saves the outcome after every send.
   - Calls `OutboxDelivery.Fail()` on failure.
   - Removes old rows with `DeleteFinishedAsync(now - OutboxDelivery.Retention, ct)`, unless a dedicated cleanup job handles retention.
   - Calls `OutboxDelivery.TriggerNextBatchAsync()` after a full batch.
7. Add a Quartz job with the `[DisallowConcurrentExecution]` attribute.
8. Register the job to run every minute using `AddJob` for a per-tenant table, or `AddGlobalJob` for a global table (passing `TenantId.None` in both the job and the command handler).
9. Map the new `DeliveryQueue` member to the job in `QuartzDeliveryTrigger.JobKeyFor`.

## Rules and pitfalls

- Before-commit handlers may only write to PostgreSQL. If the transaction fails later, nothing can roll back an external side effect such as an HTTP request or an email.
- After-commit handlers have no unit of write; if one must write, it opens its own unit through `IUnitOfWorkFactory`.
- `RemoveWhereAsync` throws if the current unit already tracks entities of that type. Run bulk deletes before loading those entities, or use a separate unit.
- `SaveChangesAsync` inside `ExecuteInTransactionAsync` flushes SQL without committing; the transaction commits only when the delegate returns.
- Do not reuse a unit of write for unrelated work after a failed transaction, as its change tracker may still hold entities from the failed attempt.
- Do not pass tracked entity instances between units. Each unit owns its `DbContext`, so create a fresh unit per request or job run.
- `CreateUnitOfRead(tenant)` and `CreateUnitOfWrite(tenant)` scope only the created unit and do not change the ambient tenant on `ITenantContextAccessor`.
- Applied migrations are immutable. Every schema change belongs in a new migration, including new enum members, because a check constraint backs each enum column.
