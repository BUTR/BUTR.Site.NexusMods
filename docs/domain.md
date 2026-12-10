# Domain model

The domain layer defines the entities, value objects, domain events, and contracts used across the backend. It has no dependency on EF Core or ASP.NET Core: [Persistence](persistence.md) maps these entities to PostgreSQL, and the [Application layer](architecture.md) runs use cases against them.

| Project | Contents |
|---|---|
| [BUTR.Site.NexusMods.Domain](../src/BUTR.Site.NexusMods.Domain) | Entities, domain events, enums, exceptions, the `Result` type, and repository and service interfaces |
| [BUTR.Site.NexusMods.Domain.Primitives](../src/BUTR.Site.NexusMods.Domain.Primitives) | Vogen value objects (`TenantId`, `AppUserId`, `ModuleId`, and others) and tenant metadata |
| [BUTR.Site.NexusMods.Domain.SourceGenerator](../src/BUTR.Site.NexusMods.Domain.SourceGenerator) | Roslyn source generator that adds identity-based equality to entities |

The Domain project targets `net10.0` and references `Mediator.Abstractions`, `NodaTime`, `System.IO.Hashing`, the Primitives project, and the source generator as an analyzer ([BUTR.Site.NexusMods.Domain.csproj](../src/BUTR.Site.NexusMods.Domain/BUTR.Site.NexusMods.Domain.csproj)). All timestamps on entities use NodaTime `Instant` values.

## Contents

- [Base abstractions](#base-abstractions)
- [Entity relationships](#entity-relationships)
- [Entities by area](#entities-by-area)
- [Domain events](#domain-events)
- [Enums](#enums)
- [Exceptions and results](#exceptions-and-results)
- [Models, helpers, extensions, and services](#models-helpers-extensions-and-services)
- [Repository interfaces](#repository-interfaces)
- [Value objects (Domain.Primitives)](#value-objects-domainprimitives)
- [Identity equality source generator](#identity-equality-source-generator)
- [UserRef](#userref)

## Base abstractions

| Type | Purpose |
|---|---|
| [IEntity](../src/BUTR.Site.NexusMods.Domain/IEntity.cs) | Empty marker interface required by the repository contracts (`class, IEntity`). |
| [ITenantEntity](../src/BUTR.Site.NexusMods.Domain/ITenantEntity.cs) | Extends `IEntity` with a `TenantId TenantId` property so persistence can apply a tenant query filter. |
| [IEntityWithEvents](../src/BUTR.Site.NexusMods.Domain/IEntityWithEvents.cs) | Exposes `DomainEvents`, `ClearDomainEvents()`, and `RestoreDomainEvents(...)`. |
| [EntityWithEvents](../src/BUTR.Site.NexusMods.Domain/EntityWithEvents.cs) | Abstract base class holding a private event list, with `AddDomainEvent` and `RemoveDomainEvent` for subclasses. |
| [TenantWithEvents](../src/BUTR.Site.NexusMods.Domain/TenantWithEvents.cs) | Combines `EntityWithEvents` and `ITenantEntity`, declaring `TenantId` as a required `[IsIdentity]` property. |
| [OutboxDeliveryEntity](../src/BUTR.Site.NexusMods.Domain/Entities/OutboxDeliveryEntity.cs) | Unmapped abstract base class for outbox rows. See [Notifications, webhooks, and outbox](#notifications-webhooks-and-outbox). |
| [IRequiresBuildingBlocks](../src/BUTR.Site.NexusMods.Domain/IRequiresBuildingBlocks.cs) | Lets an entity declare referenced rows through `IBuildingBlockCollector.Require<T>()`. |
| [IsIdentityAttribute](../src/BUTR.Site.NexusMods.Domain/Attributes/IsIdentityAttribute.cs) | Internal attribute marking the properties or fields that form an entity's identity. |
| [IEventPublisher](../src/BUTR.Site.NexusMods.Domain/Dispatch/IEventPublisher.cs) | Domain event dispatch contract. See [eventing-and-jobs.md](eventing-and-jobs.md). |

`RestoreDomainEvents` reattaches events that were cleared during a rolled-back write so a subsequent retry raises them again.

A building block is a small shared reference row (such as `ModuleEntity`, `ExceptionTypeEntity`, or an ungrouped `ModListingEntity`) that other entities point to via foreign keys. Entities implementing `IRequiresBuildingBlocks` declare those rows in `CollectRequiredBuildingBlocks`, and persistence inserts them with insert-or-ignore before writing the entity so use cases never have to create them upfront (see [persistence.md](persistence.md#building-blocks)).

### Entity conventions

Entities follow a consistent structure:

- Each entity is a `sealed partial class` so the [source generator](#identity-equality-source-generator) can emit equality members.
- Static factory methods (`Create`, `Register`, `Revoke`, or `CreateUngrouped`) construct new instances; some building blocks hide their constructors and expose only `Create`.
- Identity keys and immutable fields use `required ... { get; init; }`, while mutable state uses `private set` and changes through named methods such as `Rename`, `MarkSent`, or `RecordFailure`.
- New GUID IDs are generated with `Guid.CreateVersion7()`.
- Navigation collections are backed by private `List<T>` fields exposed as `IReadOnlyCollection<T>`.
- Entity methods throw `InvalidInputException` when an operation violates a domain rule.

## Entity relationships

The diagram below shows the primary entities and their foreign keys (statistics, logs, and outbox rows are omitted):

```mermaid
erDiagram
    TenantEntity ||--o{ ModEntity : "scopes"
    AppUserEntity ||--o{ IntegrationEntity : "owns"
    AppUserEntity ||--o{ ApiKeyEntity : "owns"
    AppUserEntity ||--o{ AppUserLinkedModEntity : "linked mods"
    AppUserEntity ||--o{ AppUserLinkedModuleEntity : "linked modules"
    AppUserEntity ||--o{ UserNotificationPreferenceEntity : "preferences"
    AppUserEntity ||--o{ AppUserRevokedTokenEntity : "revoked tokens"
    IntegrationEntity ||--o{ AppUserRoleGrantEntity : "role grants"
    IntegrationEntity ||--o{ AppUserToOwnedTenantEntity : "owned tenants"
    IntegrationEntity ||--o{ IntegrationLinkedListingEntity : "linked listings"
    ModEntity ||--o{ ModListingEntity : "groups"
    ModEntity ||--o{ AppUserLinkedModEntity : "shared with"
    ModListingEntity ||--o{ ModLinkedModuleEntity : "exposes"
    ModListingEntity ||--o{ ModProviderUserLinkedModEntity : "authors"
    ModListingEntity ||--o{ ModToReleaseEntity : "releases"
    ModListingEntity ||--o{ IntegrationLinkedListingEntity : "claimed by"
    ModuleEntity ||--o{ ModLinkedModuleEntity : "provided by"
    ModuleEntity ||--o{ AppUserLinkedModuleEntity : "linked users"
    ModProviderUserEntity ||--o{ ModProviderUserLinkedModEntity : "links"
    CrashReportEntity ||--o{ CrashReportToModuleEntity : "loaded modules"
    CrashReportEntity ||--o{ CrashReportToExceptionTypeEntity : "exceptions"
    CrashReportEntity ||--o{ CrashReportToFileIdEntity : "source files"
    CrashReportEntity ||--o| CrashReportToMetadataEntity : "metadata"
    CrashReportEntity ||--o{ AppUserCrashReportFeedbackEntity : "feedback"
    CrashReportToModuleEntity }o--|| CrashReportModuleManifestEntity : "manifest"
    CrashReportToModuleEntity }o--|| ModuleEntity : "module"
    CrashReportToModuleEntity }o--o| ModListingEntity : "listing"
    CrashReportToExceptionTypeEntity }o--|| ExceptionTypeEntity : "type"
    WebhookSubscriptionEntity ||--o{ WebhookDeliveryEntity : "deliveries"
    EventLogEntity ||--o{ WebhookDeliveryEntity : "event"
```

## Entities by area

In the tables below, "Key" is the primary key declared in [Configurations](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations), and "Tenant" is "yes" when the entity implements `ITenantEntity`. Unless noted otherwise, the `[IsIdentity]` properties match the primary key.

### Users and identity

| Entity | Table | Key | Tenant | Purpose and relations |
|---|---|---|---|---|
| [AppUserEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserEntity.cs) | `user.user` | `Id` | no | Site account owning integrations, linked mods and modules, notification preferences, revoked tokens, and crash report feedback. |
| [AppUserRevokedTokenEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserRevokedTokenEntity.cs) | `user.revoked_token` | `UserId`, `TokenUid` | no | Signed-out session token, retained until the token's expiration (`ExpiresAt`). |
| [ApiKeyEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ApiKeyEntity.cs) | `eventing.api_key` | `Id` | no | Personal API key storing `KeyPrefix` and `KeyHash` (never the raw key). State transitions go through `Revoke` and `TouchLastUsed`. |
| [UserNotificationPreferenceEntity](../src/BUTR.Site.NexusMods.Domain/Entities/UserNotificationPreferenceEntity.cs) | `user.notification_preference` | `UserId`, `Type` | no | `NotificationChannel` flags a user has chosen for one `NotificationType`. |
| [AppUserCrashReportFeedbackEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserCrashReportFeedbackEntity.cs) | `user.user_crash_report_feedback` | `TenantId`, `UserId`, `CrashReportId` | yes | A user's `CrashReportStatus` and comment on a crash report. |
| [AppUserLinkedModEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserLinkedModEntity.cs) | `user.user_linked_mod` | `TenantId`, `UserId`, `ModId`, `LinkType` | yes | Mod-level ownership or sharing link pointing at a `ModEntity`. |
| [AppUserLinkedModuleEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserLinkedModuleEntity.cs) | `user.user_linked_module` | `TenantId`, `UserId`, `ModuleId`, `LinkType` | yes | Staff link from a user to a module ID; requires its `ModuleEntity` building block. |

`AppUserEntity` enforces account lifecycle rules:

- `Register` creates an account with a new ID, trims the username, and calls `ChangeEmail` when an email is provided.
- `ChangeEmail` and `RefreshEmailConfirmation` mint a 20-byte random token encoded in Crockford base32 and raise `EmailConfirmationRequestedEvent`. `ConfirmEmail` accepts that token for one day.
- `MetadataVersion` increments whenever data embedded in auth tokens changes (integrations, roles, owned tenants, username, email, or the email-confirmed flag). `BumpMetadataVersion` raises `UserTokenStateChangedEvent`.
- `RevokeAllTokens` increments `TokenGeneration` to invalidate every active token held by the user and raises `UserTokenStateChangedEvent`.
- `IsSuperAdmin` is a global per-user flag rather than a tenant-scoped role grant.
- `SetDiscordNotificationDelivery` requires a webhook URL when the mode is `Webhook`.
- `LinkModule` and `LinkMod` reject unknown link types and ignore duplicates.

See [authentication.md](authentication.md) for how tokens use `MetadataVersion` and `TokenGeneration`.

### Integrations and roles

| Entity | Table | Key | Tenant | Purpose and relations |
|---|---|---|---|---|
| [IntegrationEntity](../src/BUTR.Site.NexusMods.Domain/Entities/IntegrationEntity.cs) | `user.integration` | `IntegrationType`, `IntegrationUserId` | no | External identity (Nexus Mods, Discord, GOG, Steam, GitHub) linked to one `AppUserEntity`, with encrypted configuration in `ConfigurationEnc`. |
| [AppUserRoleGrantEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserRoleGrantEntity.cs) | `user.user_role_grant` | `TenantId`, `IntegrationType`, `IntegrationUserId`, `Role` | yes | Staff role in one tenant, granted to an integration identity. |
| [AppUserToOwnedTenantEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AppUserToOwnedTenantEntity.cs) | `user.user_owned_tenant` | `TenantId`, `IntegrationType`, `IntegrationUserId` | yes | Tenant owned by an integration identity. |
| [IntegrationLinkedListingEntity](../src/BUTR.Site.NexusMods.Domain/Entities/IntegrationLinkedListingEntity.cs) | `user.integration_linked_listing` | `TenantId`, `IntegrationType`, `IntegrationUserId`, `ModProviderType`, `ProviderModId`, `LinkType` | yes | Claim by an integration identity on a provider listing. The `[IsIdentity]` set omits `LinkType`. |

Roles are attached to login-capable external identities (`IntegrationType.IsLoginCapable()`, currently `NexusMods` and `Steam`) rather than directly to site accounts. An account's effective role is the highest role across the login identities it owns, so roles travel with an identity if it is detached or merged into another account. `AppUserRoleGrantEntity.MarkGranted(ownerUserId)` raises `RoleGrantedEvent` separately from `Create` so merges can copy existing grants without re-announcing them.

`IntegrationEntity` tracks credential health and lifecycle events:

- `MarkValidated` clears `InvalidatedAt` and `ReauthNotifiedAt`.
- `MarkInvalidated` sets `InvalidatedAt` on the first failure and raises `IntegrationNeedsReauthEvent` on each call until `ReauthNotifiedAt` is set.
- `MarkDetached` and `MarkRemoved` raise `IntegrationDetachedEvent` and `IntegrationRemovedEvent`, respectively.
- `Create` raises `IntegrationLinkedEvent`, including on re-links where an upsert refreshes the existing row.

### Tenants

| Entity | Table | Key | Tenant | Purpose and relations |
|---|---|---|---|---|
| [TenantEntity](../src/BUTR.Site.NexusMods.Domain/Entities/TenantEntity.cs) | `tenant.tenant` | `Id` (`TenantId`) | no | Building block with one row per tenant and its `Name`, seeded from `TenantId.Values` in [TenantEntityConfiguration](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations/TenantEntityConfiguration.cs). |
| [AutocompleteEntity](../src/BUTR.Site.NexusMods.Domain/Entities/AutocompleteEntity.cs) | `autocomplete.autocomplete` | `TenantId`, `Id` | yes | Autocomplete entry (`Type`, `Value`) for filter inputs. |

[Models/TenantModel](../src/BUTR.Site.NexusMods.Domain/Models/TenantModel.cs) is a plain record carrying `TenantId` and `Name`. See [Tenants and game domains](#tenants-and-game-domains) for how tenants are enabled and mapped to game domains.

### Mods and provider data

In this model, a **mod** is an internal grouping, a **listing** is a single page on an external provider (such as a Nexus Mods mod or a Steam Workshop item), and a **module** is a game module ID exposed by released files. See [mods-and-providers.md](mods-and-providers.md) for the scanner and provider sync pipelines.

| Entity | Table | Key | Tenant | Purpose and relations |
|---|---|---|---|---|
| [ModEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModEntity.cs) | `mod.mod` | `TenantId`, `Id` | yes | Aggregate root grouping listings and holding user links (`LinkedUsers`). `DisplayId` is assigned by the `mod.mod_display_id_seq` sequence. |
| [ModListingEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModListingEntity.cs) | `mod.mod_listing` | `TenantId`, `ModProviderType`, `ProviderModId` | yes | One provider listing, with linked modules, provider users, releases, and integration links. `ModId` is null while ungrouped. |
| [ModLinkedModuleEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModLinkedModuleEntity.cs) | `mod.mod_linked_module` | `TenantId`, `ModProviderType`, `ModId`, `ModuleId`, `LinkType` | yes | Module exposed by a listing. `CreatedBy` is null for scanner-created rows. |
| [ModToReleaseEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModToReleaseEntity.cs) | `mod.mod_to_release` | `TenantId`, `ModProviderType`, `ModId`, `ModProviderFileId`, `ModuleId`, `ModuleVersion` | yes | Module manifest discovered in a released file. Holds and disposes `GenericManifest` and `FullManifest` as `JsonDocument` instances. |
| [ModProcessedFileEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModProcessedFileEntity.cs) | `mod.mod_processed_file` | `TenantId`, `ModProviderType`, `ModId`, `ModProviderFileId` | yes | Scan outcome of one provider file (`Status`, `ModuleCount`, `AttemptCount`). |
| [ModProviderUserEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModProviderUserEntity.cs) | `mod.mod_user` | `ModProviderType`, `UserId` | no | Building block for a user on a provider. `Rename` raises `ModProviderUserRenamedEvent`. |
| [ModProviderUserLinkedModEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModProviderUserLinkedModEntity.cs) | `mod.mod_user_linked_mod` | `TenantId`, `UserId`, `ModProviderType`, `ModId`, `LinkType` | yes | Links a provider user to a listing; `Create` rejects mismatches between user and listing provider types. |
| [ModuleEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModuleEntity.cs) | `module.module` | `TenantId`, `ModuleId` | yes | Building block for one module ID. |

`ModEntity` enforces the grouping rules:

- `Rename` raises `ModRenamedEvent` with the previous name, only when the name actually changes.
- `SplitOff(listing)` moves a listing into a newly created mod, raises `ModListingSplitEvent`, and returns that new mod. It rejects listings belonging to another mod as well as the last remaining listing of a mod; the caller saves the new mod and copies ownership links.
- `MergeFrom(source)` transfers every listing from `source` into the target mod and raises `ModsMergedEvent`. It rejects self-merges, cross-tenant merges, and merges where both mods hold a listing from a provider limited to one listing per mod (`ModProviderType.AllowsMultiplePerMod()` is true only for `SteamWorkshopItem`). The caller moves ownership links and deletes the emptied source mod.

On `ModListingEntity`, `GroupInto` and `Ungroup` always update `ModId` and `Mod` together, with `Ungroup` resetting `LinkType` to `BySystem`. `ConfirmApiOwnership` upgrades a `BySystem` link to `ByAPIConfirmation`.

### Crash reports

See [crash-reports.md](crash-reports.md) for details on ingest, fingerprint grouping, and the search tables.

| Entity | Table | Key | Tenant | Purpose and relations |
|---|---|---|---|---|
| [CrashReportEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportEntity.cs) | `crash_report.crash_report` | `TenantId`, `Id` | yes | One crash report, with metadata, file IDs, modules, exception types, and user feedback. `Create` raises `CrashReportCreatedEvent`. |
| [CrashReportToMetadataEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportToMetadataEntity.cs) | `crash_report.crash_report_to_metadata` | `TenantId`, `CrashReportId` | yes | Launcher, loader, runtime, and operating system data, plus `AdditionalData` as JSON. |
| [CrashReportToFileIdEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportToFileIdEntity.cs) | `crash_report.crash_report_to_file` | `TenantId`, `CrashReportId`, `FileId` | yes | Uploaded file from which a report originated. |
| [CrashReportToModuleEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportToModuleEntity.cs) | `crash_report.crash_report_to_module` | `TenantId`, `CrashReportId`, `ModuleId` | yes | Module loaded at crash time, with `InvolvedIndex` set when it appears in the stack trace. Requires its module, listing, and manifest building blocks. |
| [CrashReportToExceptionTypeEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportToExceptionTypeEntity.cs) | `crash_report.crash_report_to_exception_type` | `TenantId`, `CrashReportId`, `OrderIndex` | yes | One exception in the chain, with an optional involved module. |
| [CrashReportModuleManifestEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportModuleManifestEntity.cs) | `crash_report.crash_report_module_manifest` | `TenantId`, `Hash` | yes | Building block for one module manifest keyed by hash. Holds and disposes two `JsonDocument` values. |
| [ExceptionTypeEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ExceptionTypeEntity.cs) | `exception.exception_type` | `TenantId`, `ExceptionTypeId` | yes | Building block for one exception type name. |
| [CrashReportSearchEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportSearchEntity.cs) | `crash_report.crash_report_search` | `TenantId`, `Id` | yes | Flattened search row built by `Create(crashReport)`, holding the fingerprint and module arrays. |
| [CrashReportSearchInvolvedEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportSearchInvolvedEntity.cs) | `crash_report.crash_report_search_involved` | `TenantId`, `Id`, `InvolvedIndex` | yes | One involved module entry for a search row. |
| [CrashReportGroupSearchEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportGroupSearchEntity.cs) | `crash_report.crash_report_group_search` | `TenantId`, `Fingerprint` | yes | Rollup of search rows sharing one fingerprint, read by the grouped view. |
| [CrashReportFingerprintEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportFingerprintEntity.cs) | `crash_report.crash_report_fingerprint` | `TenantId`, `Fingerprint`, `UserId` | yes | A user's `CrashReportFingerprintStatus` and comment on a fingerprint group. |
| [CrashReportSavedViewEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportSavedViewEntity.cs) | `crash_report.crash_report_saved_view` | `TenantId`, `UserId`, `ViewId` | yes | Saved filter set with a string `Payload`; `CopyForUser` clones it to another user. |
| [CrashReportProcessedFileEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportProcessedFileEntity.cs) | `crash_report.crash_report_processed_file` | `TenantId`, `FileId` | yes | Outcome of an ingest attempt for one file. |

`CrashReportSearchEntity.Create` computes the report fingerprint in four steps:

1. Take the type of the exception with the highest `OrderIndex` (or `ExceptionTypeId.None`).
2. Take the first five lines of the exception text that start with `at `.
3. Append `ModuleId:ModuleVersion` for each involved module, sorted ordinally.
4. Join the parts with `\n`, hash them with XxHash64, and encode the hash using `CrockfordBase32`.

Because the game version is excluded from the hash, a single fingerprint group can span multiple game versions. `CrashReportGroupSearchEntity.GameVersions` tracks all of them in natural sort order: both `CreateDelta` and `MergedWith` sort with `NaturalStringComparer` so the array matches the SQL backfill's `natural` collation. In a delta, `Count` holds the number of newly added members, and the upsert adds that delta to the stored count so concurrent writers do not drop increments.

`CrashReportProcessedFileEntity.IsRetryDue` retries `Failed` files with exponential backoff (1, 2, 4, ... hours) up to `MaxFailedAttempts` (8). That places the eighth attempt roughly five days after the first, inside the 15-day window of the hourly job.

### Statistics

These entities store precomputed aggregates for the statistics pages, populated by Quartz jobs such as `CrashReportsPerDayAnalyzerJob`.

| Entity | Table | Key | Tenant | Purpose |
|---|---|---|---|---|
| [StatisticsCrashReportsPerDayEntity](../src/BUTR.Site.NexusMods.Domain/Entities/StatisticsCrashReportsPerDayEntity.cs) | `statistics.crash_report_per_day` | `TenantId`, `Date`, `GameVersion`, `ModProviderType`, `ModId`, `ModuleId`, `ModuleVersion` | yes | Crash count per day and module version |
| [StatisticsCrashReportsPerMonthEntity](../src/BUTR.Site.NexusMods.Domain/Entities/StatisticsCrashReportsPerMonthEntity.cs) | `statistics.crash_report_per_month` | Same as per day | yes | Crash count per month and module version |
| [StatisticsCrashScoreInvolvedEntity](../src/BUTR.Site.NexusMods.Domain/Entities/StatisticsCrashScoreInvolvedEntity.cs) | `statistics.crash_score_involved` | `TenantId`, `Id` | yes | Involved, not-involved, and total counts plus a `Score` per game version and module version |
| [StatisticsTopExceptionsTypeEntity](../src/BUTR.Site.NexusMods.Domain/Entities/StatisticsTopExceptionsTypeEntity.cs) | `statistics.top_exceptions_type` | `TenantId`, `ExceptionTypeId` | yes | Crash count per exception type |

The per-day and per-month entities share the abstract [StatisticsCrashReportsPerDateEntity](../src/BUTR.Site.NexusMods.Domain/Entities/StatisticsCrashReportsPerDateEntity.cs), which does not implement `IEntity`; only the two sealed subclasses implement `ITenantEntity`.

### Notifications, webhooks, and outbox

[OutboxDeliveryEntity](../src/BUTR.Site.NexusMods.Domain/Entities/OutboxDeliveryEntity.cs) defines the shared delivery state for all outbox rows: `Status`, `Attempts`, `NextAttemptAt`, `LastAttemptAt`, `LastError` (truncated to 1024 characters), and `CreatedAt`. `Enqueue` schedules a new row for immediate delivery and raises `DeliveryQueuedEvent`, while `MarkSent`, `MarkFailed`, and `MarkDead` transition the row across `DeliveryStatus` values. See [persistence.md](persistence.md#the-outbox-pattern-and-reconciliation) for the delivery jobs.

| Entity | Table | Key | Tenant | Purpose and relations |
|---|---|---|---|---|
| [NotificationDeliveryEntity](../src/BUTR.Site.NexusMods.Domain/Entities/NotificationDeliveryEntity.cs) | `user.notification_delivery` | `DeliveryId` | no | One notification for one user over one channel. Unscoped because users are global. |
| [EmailConfirmationDeliveryEntity](../src/BUTR.Site.NexusMods.Domain/Entities/EmailConfirmationDeliveryEntity.cs) | `user.email_confirmation_delivery` | `DeliveryId` | no | Request to send an email confirmation link. Stores neither address nor token; the job reads the current values so stale requests send nothing. |
| [WebhookSubscriptionEntity](../src/BUTR.Site.NexusMods.Domain/Entities/WebhookSubscriptionEntity.cs) | `eventing.webhook_subscription` | `TenantId`, `SubscriptionId` | yes | User webhook endpoint with subscribed event types and protected secret. Its `[IsIdentity]` set also includes `UserId`. |
| [WebhookDeliveryEntity](../src/BUTR.Site.NexusMods.Domain/Entities/WebhookDeliveryEntity.cs) | `eventing.webhook_delivery` | `TenantId`, `DeliveryId` | yes | One delivery of an `EventLogEntity` to a subscription. |
| [EventLogEntity](../src/BUTR.Site.NexusMods.Domain/Entities/EventLogEntity.cs) | `eventing.event` | `TenantId`, `EventId` | yes | Stored outgoing event with `Type`, `Payload`, `ModuleIds`, and `ModPairs`. |

`WebhookSubscriptionEntity.RecordFailure` increments `ConsecutiveFailures`, disabling the subscription and raising `WebhookAutoDisabledEvent` once it reaches the threshold. Re-enabling a disabled subscription through `Update` resets the failure counter.

### Jobs and inbox

| Entity | Table | Key | Tenant | Purpose |
|---|---|---|---|---|
| [QuartzExecutionLogEntity](../src/BUTR.Site.NexusMods.Domain/Entities/QuartzExecutionLogEntity.cs) | `quartz.quartz_log` | `RunInstanceId`, `JobName`, `JobGroup`, `TriggerName`, `TriggerGroup`, `FireTimeUtc` | no | One Quartz job run with its outcome and error details |
| [GitHubWebhookEventEntity](../src/BUTR.Site.NexusMods.Domain/Entities/GitHubWebhookEventEntity.cs) | `github.webhook_event` | `DeliveryId` | no | Merged pull request received from GitHub, retained until processed |

`QuartzExecutionLogEntity` carries a `TenantId` property without implementing `ITenantEntity`; `LogId` and `DateAddedUtc` are nullable so upserts let the database column defaults populate them when null. `GitHubWebhookEventEntity` caps retries at `MaxAttempts = 5`, and `MarkFailed` truncates the error text to 2000 characters. See [eventing-and-jobs.md](eventing-and-jobs.md) for both pipelines.

### JSON models

[Entities/Json](../src/BUTR.Site.NexusMods.Domain/Entities/Json) defines records serialized as JSON by entities and handlers:

| Type | Content |
|---|---|
| `ModManifest`, `ModUpdateInfo`, `ModManifestMetadataModel` | Game-neutral module manifest: ID, name, version, flags, URL, update info, and extra key-value pairs |
| `ModuleInfoModel`, `SubModuleInfoModel`, `SubModuleInfoTagModel`, `DependentModuleModel`, `ApplicationVersionRangeModel` | Parsed shape of a Bannerlord `SubModule.xml` |
| `QuartzExecutionLogDetailModel` | Execution details and error information for a Quartz job run |

## Domain events

Every domain event implements [IAppEvent](../src/BUTR.Site.NexusMods.Domain/Events/IAppEvent.cs). Entities enqueue events via `AddDomainEvent`, and the unit of write collects and dispatches them through `IEventPublisher` (see [eventing-and-jobs.md](eventing-and-jobs.md) and [persistence.md](persistence.md#domain-events-and-the-write-lifecycle)).

| Event | Raised by | Carries |
|---|---|---|
| [CrashReportCreatedEvent](../src/BUTR.Site.NexusMods.Domain/Events/CrashReportCreatedEvent.cs) | `CrashReportEntity.Create` | The `CrashReportEntity` |
| [DeliveryQueuedEvent](../src/BUTR.Site.NexusMods.Domain/Events/DeliveryQueuedEvent.cs) | `OutboxDeliveryEntity.Enqueue`, called by each outbox `Create` | `DeliveryQueue`, `TenantId` |
| [EmailConfirmationRequestedEvent](../src/BUTR.Site.NexusMods.Domain/Events/EmailConfirmationRequestedEvent.cs) | `AppUserEntity.ChangeEmail`, `RefreshEmailConfirmation` | `AppUserId` only |
| [IntegrationLinkedEvent](../src/BUTR.Site.NexusMods.Domain/Events/IntegrationLinkedEvent.cs) | `IntegrationEntity.Create` | `AppUserId`, `IntegrationType` |
| [IntegrationDetachedEvent](../src/BUTR.Site.NexusMods.Domain/Events/IntegrationDetachedEvent.cs) | `IntegrationEntity.MarkDetached` | `AppUserId` of the original owner, `IntegrationType` |
| [IntegrationRemovedEvent](../src/BUTR.Site.NexusMods.Domain/Events/IntegrationRemovedEvent.cs) | `IntegrationEntity.MarkRemoved` | `AppUserId`, `IntegrationType` |
| [IntegrationNeedsReauthEvent](../src/BUTR.Site.NexusMods.Domain/Events/IntegrationNeedsReauthEvent.cs) | `IntegrationEntity.MarkInvalidated` | `AppUserId`, `IntegrationType` |
| [ModRenamedEvent](../src/BUTR.Site.NexusMods.Domain/Events/ModRenamedEvent.cs) | `ModEntity.Rename` | The `ModEntity`, the old `ModName` |
| [ModListingSplitEvent](../src/BUTR.Site.NexusMods.Domain/Events/ModListingSplitEvent.cs) | `ModEntity.SplitOff` | `TenantId`, source `ModId`, new `ModId`, `ModProviderType`, `ModProviderModId` |
| [ModsMergedEvent](../src/BUTR.Site.NexusMods.Domain/Events/ModsMergedEvent.cs) | `ModEntity.MergeFrom` | `TenantId`, source `ModId`, target `ModId` |
| [ModProviderUserRenamedEvent](../src/BUTR.Site.NexusMods.Domain/Events/ModProviderUserRenamedEvent.cs) | `ModProviderUserEntity.Rename` | The `ModProviderUserEntity`, the old name |
| [RoleGrantedEvent](../src/BUTR.Site.NexusMods.Domain/Events/RoleGrantedEvent.cs) | `AppUserRoleGrantEntity.MarkGranted` | `AppUserId` of the owner, `ApplicationRole` |
| [UserTokenStateChangedEvent](../src/BUTR.Site.NexusMods.Domain/Events/UserTokenStateChangedEvent.cs) | `AppUserEntity.BumpMetadataVersion`, `RevokeAllTokens`, `AppUserRevokedTokenEntity.Revoke` | `AppUserId` |
| [WebhookAutoDisabledEvent](../src/BUTR.Site.NexusMods.Domain/Events/WebhookAutoDisabledEvent.cs) | `WebhookSubscriptionEntity.RecordFailure` | `AppUserId`, subscription name |

Only entity methods raise these events. `AddOrIgnoreAsync` dispatches an entity's events only when the row is actually inserted, which `AppUserRevokedTokenEntity` relies on so a duplicate sign-out of the same token inserts nothing and raises nothing.

## Enums

| Enum | Values | Meaning |
|---|---|---|
| [AppUserToModLinkType](../src/BUTR.Site.NexusMods.Domain/Enums/AppUserToModLinkType.cs) | `ByStaff = 1`, `ByAPIConfirmation = 3` | How a user or provider user obtained a link to a mod or listing |
| [AppUserToModuleLinkType](../src/BUTR.Site.NexusMods.Domain/Enums/AppUserToModuleLinkType.cs) | `ByStaff = 1` | How a user obtained a link to a module |
| [ModListingLinkType](../src/BUTR.Site.NexusMods.Domain/Enums/ModListingLinkType.cs) | `ByStaff = 1`, `ByAPIConfirmation = 3`, `BySystem = 4` | How a listing joined its mod (`BySystem` is a scanner row with no user) |
| [ModToModuleLinkType](../src/BUTR.Site.NexusMods.Domain/Enums/ModToModuleLinkType.cs) | `ByStaff = 1`, `ByUnverifiedFileExposure = 2` | How a module was linked to a listing |
| [ModProviderType](../src/BUTR.Site.NexusMods.Domain/Enums/ModProviderType.cs) | `None`, `NexusModsMod`, `SteamWorkshopItem`, `GitHubRepository` | Listing provider; [ModProviderTypeExtensions](../src/BUTR.Site.NexusMods.Domain/Enums/ModProviderTypeExtensions.cs) maps it to an `IntegrationType` |
| [ModFileProcessStatus](../src/BUTR.Site.NexusMods.Domain/Enums/ModFileProcessStatus.cs) | `NoModules`, `HasModules`, `Failed`, `Deferred` | Scan outcome of a provider file (`Deferred` keeps a file pending without counting a failed attempt) |
| [CrashReportStatus](../src/BUTR.Site.NexusMods.Domain/Enums/CrashReportStatus.cs) | `New = 1` to `Fixed = 7` | User status for one crash report |
| [CrashReportFingerprintStatus](../src/BUTR.Site.NexusMods.Domain/Enums/CrashReportFingerprintStatus.cs) | `Unresolved = 1` to `Fixed = 6` | User status for one fingerprint group |
| [CrashReportFileProcessStatus](../src/BUTR.Site.NexusMods.Domain/Enums/CrashReportFileProcessStatus.cs) | `Ignored`, `Failed`, `UnhandledVersion` | Outcome of a crash report file ingest |
| [IntegrationType](../src/BUTR.Site.NexusMods.Domain/Enums/IntegrationType.cs) | `None`, `NexusMods`, `Discord`, `GOG`, `Steam`, `GitHub` | External identity provider |
| [NotificationType](../src/BUTR.Site.NexusMods.Domain/Enums/NotificationType.cs) | `None` and eight types | Reason for a notification (`IntegrationUnlinked` covers both removal and detach) |
| [NotificationChannel](../src/BUTR.Site.NexusMods.Domain/Enums/NotificationChannel.cs) | `[Flags]`: `None`, `Email`, `Discord` | Delivery channels (each delivery row targets a single channel) |
| [NotificationDefaults](../src/BUTR.Site.NexusMods.Domain/Enums/NotificationDefaults.cs) | Static class | Lists every notification type and its default channel (`None` for the two crash report types, `Email` for the rest) |
| [DiscordNotificationMode](../src/BUTR.Site.NexusMods.Domain/Enums/DiscordNotificationMode.cs) | `DirectMessage`, `Webhook` | How a user receives Discord notifications |
| [DeliveryQueue](../src/BUTR.Site.NexusMods.Domain/Enums/DeliveryQueue.cs) | `Webhooks`, `Notifications`, `EmailConfirmations` | Outbox table and its corresponding delivery job |
| [DeliveryStatus](../src/BUTR.Site.NexusMods.Domain/Enums/DeliveryStatus.cs) | `Pending`, `Sent`, `Dead` | Outbox row state (`Dead` is terminal) |
| [GitHubWebhookEventStatus](../src/BUTR.Site.NexusMods.Domain/Enums/GitHubWebhookEventStatus.cs) | `Pending`, `Processed`, `Failed` | Processing state of a received GitHub event |

The crash report models also define `GenericSuggestedFixType` and `ModuleSuggestedFixType` (see [Models, helpers, extensions, and services](#models-helpers-extensions-and-services)).

### Enum values are database schema

`BaseAppDbContext` calls `UseAllCheckConstraints()` from `EFCore.CheckConstraints` ([BaseAppDbContext.cs](../src/BUTR.Site.NexusMods.Server.Persistence/Repository/BaseAppDbContext.cs)), generating a database check constraint for every non-flags enum column. Depending on whether the enum values are contiguous, the model snapshot emits either a range (`status BETWEEN 1 AND 7`) or a list (`link_type IN (1, 3)`). The `[Flags]` enum `NotificationChannel` has no check constraint in the snapshot.

Adding an enum member alters that constraint and requires a new EF migration; inserts using the new value will fail until the migration runs.

## Exceptions and results

All domain exceptions derive from the abstract [DomainException](../src/BUTR.Site.NexusMods.Domain/Exceptions/DomainException.cs), and [ExceptionToProblemDetails](../src/BUTR.Site.NexusMods.Application/Shared/Services/ExceptionToProblemDetails.cs) maps each one to an HTTP status code:

| Exception | HTTP status | Use |
|---|---|---|
| `NotFoundException` | 404 | The entity does not exist |
| `RegistrationRequiredException` | 404 | The external identity is proven but has no site account; `Ticket` is returned in the `registrationTicket` extension so registration can reuse the one-time proof |
| `AccessDeniedException` | 403 | The caller lacks the required role |
| `InvalidInputException` | 400 | The input violates a domain rule |
| `FailureException` | 400 | The operation failed |
| `CriticalFailureException` | 500 | An unexpected error occurred |

Responses for a `DomainException` include the exception message; any other exception returns "An unexpected error occurred."

[`Result` and `Result<T>`](../src/BUTR.Site.NexusMods.Domain/Results/Result.cs) represent either success or a `DomainException` stored in `Error` (`IsSuccess` is true when `Error` is null). Implicit conversions keep handler code concise:

- Handlers return `Result.Success()` or a `T` value directly (passing a null `T` throws `ArgumentNullException`).
- Returning a `DomainException` such as `new NotFoundException("...")` converts implicitly to a failed result.
- A failed `Result` converts implicitly to a failed `Result<T>`.

Entity methods throw rather than returning `Result`. The Mediator pipeline behavior [ExceptionToResultBehavior](../src/BUTR.Site.NexusMods.Application/Behaviors/ExceptionToResultBehavior.cs) catches `DomainException` and converts it to the handler's result type via the implicit operator, logs any other exception and returns a `CriticalFailureException` result, or rethrows when the response type has no matching conversion operator. See [server-api.md](server-api.md) for how controllers map results to HTTP responses.

## Models, helpers, extensions, and services

| Type | Purpose |
|---|---|
| [Models/CompatibilityScore](../src/BUTR.Site.NexusMods.Domain/Models/CompatibilityScore) | Request and result records for module compatibility scores (a request module without a version uses an empty `ModuleVersion`) |
| [Models/CrashReports](../src/BUTR.Site.NexusMods.Domain/Models/CrashReports) | `ModuleSuggestedFix` (`Update`, `Downgrade`, `Remove`), `GenericSuggestedFix` (`VerifyFiles`), and `ModuleUpdate` |
| [CrockfordBase32](../src/BUTR.Site.NexusMods.Domain/Helpers/CrockfordBase32.cs) | Uppercase base32 without padding or the letters I, L, O, and U. A `ulong` always encodes to 13 characters. Used for fingerprints and email confirmation tokens. |
| [NaturalStringComparer](../src/BUTR.Site.NexusMods.Domain/Helpers/NaturalStringComparer.cs) | Compares digit runs numerically, matching the database `natural` collation (ICU `und-u-kn-true`). Intended for ASCII version and ID strings rather than arbitrary text. |
| [QueryableExtensions](../src/BUTR.Site.NexusMods.Domain/Extensions/QueryableExtensions.cs) | `WhereIf` and `OrderByIf` apply a filter or sort conditionally |
| [StringExtensions](../src/BUTR.Site.NexusMods.Domain/Extensions/StringExtensions.cs) | Internal `SplitLines` span enumerator handling `\r\n`, `\r`, and `\n` |
| [ICrashReportDiagnosticService](../src/BUTR.Site.NexusMods.Domain/Services/ICrashReportDiagnosticService.cs) | Per-tenant keyed service producing module suggestions, module updates, and compatibility scores. Only Bannerlord registers an implementation (`BannerlordCrashReportDiagnosticService`), so callers receive null for other tenants. |
| [ITenantContextAccessor](../src/BUTR.Site.NexusMods.Domain/Services/ITenantContextAccessor.cs) | Gets or sets the current `TenantId` for the request or job scope, implemented on the server by `TenantContextAccessor`. |

## Repository interfaces

Repository contracts live in [Repository](../src/BUTR.Site.NexusMods.Domain/Repository). See [persistence.md](persistence.md) for the EF Core implementations, tenant scoping, and transaction lifecycle.

| Interface | Members |
|---|---|
| [IQueryContext](../src/BUTR.Site.NexusMods.Domain/Repository/IQueryContext.cs) | `Query<TEntity>()`. Read-only helpers accept this interface so they work with both read and write units. |
| [IUnitOfRead](../src/BUTR.Site.NexusMods.Domain/Repository/IUnitOfRead.cs) | `IQueryContext` plus disposal |
| [IUnitOfWrite](../src/BUTR.Site.NexusMods.Domain/Repository/IUnitOfWrite.cs) | `Add`, `AddRange`, `AddOrIgnoreAsync`, `AddOrIgnoreRangeAsync`, `AddOrUpdateAsync`, `UpsertAsync`, `Remove`, `RemoveWhereAsync`, `ExecuteInTransactionAsync`, `SaveChangesAsync` |
| [IUnitOfWorkFactory](../src/BUTR.Site.NexusMods.Domain/Repository/IUnitOfWorkFactory.cs) | Creates a unit of read or write for the current tenant or an explicit `TenantId` |
| [UnitOfWriteExtensions](../src/BUTR.Site.NexusMods.Domain/Repository/UnitOfWriteExtensions.cs) | `ReplaceAllAsync` removes matching rows and inserts replacements within a single transaction |

Inside `ExecuteInTransactionAsync`, `SaveChangesAsync` flushes changes within the enclosing transaction; outside it, `SaveChangesAsync` opens its own transaction with the same domain event handling.

## Value objects (Domain.Primitives)

Every ID and constrained string in the domain is a [Vogen](https://github.com/SteveDunn/Vogen) value object. Commands accept these types directly so handlers do not parse raw strings.

### How to declare a primitive

Each primitive lives in its own file following the same template:

```csharp
using TType = ModuleId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModuleId : IHasMaxLength
{
    public static int MaxLength => 256;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}
```

- [VogenConfiguration.cs](../src/BUTR.Site.NexusMods.Domain.Primitives/VogenConfiguration.cs) sets the assembly default to `Conversions.SystemTextJson | Conversions.TypeConverter`.
- String primitives implement [IHasMaxLength](../src/BUTR.Site.NexusMods.Domain.Primitives/IHasMaxLength.cs) and validate with [VogenValidations.MaxLength](../src/BUTR.Site.NexusMods.Domain.Primitives/VogenValidations.cs). `BaseAppDbContext.OnModelCreating` reads `MaxLength` through `VogenUtils.TryGetMaxLength` and applies it as the column length when an entity configuration does not specify one.
- Primitives with a named empty value implement [`IHasDefaultValue<T>`](../src/BUTR.Site.NexusMods.Domain.Primitives/IHasDefaultValue.cs) and expose `None` or `Empty`.
- [IApiStringEnum](../src/BUTR.Site.NexusMods.Domain.Primitives/IApiStringEnum.cs) marks a string primitive with a fixed set of known instances so OpenAPI's `VogenSchemaTransformer` emits it as a string enum (it has no runtime effect).
- `NormalizeInput` runs before `Validate`; currently only `GitHubRepositoryId` uses it.

### Inventory

| Primitive | Underlying type | Validation or normalization | Special instances and helpers |
|---|---|---|---|
| `TenantId` | `byte` | Known-instance deserialization | `None` (0), `Bannerlord` (1), `Rimworld` (2), `StardewValley` (3), `Valheim` (4), `Terraria` (5), `Error` (255), `Values`, `PublicValues`, `FromTenant`, `ToGameDomain`, `ToName`, `IsPublic` |
| `NexusModsGameDomain` | `string` | Max 64, known-instance deserialization | `None`, one instance per tenant, `Values`, `TryParse(url)`, `FromGameDomain`, `ToTenant` |
| `AppUserId` | `Guid` | None | `None` (`Guid.Empty`) |
| `ApplicationRole` | `string` | Max 64, known-instance deserialization, `IApiStringEnum` | `Anonymous` (default), `User`, `Moderator`, `Administrator`, `SuperAdministrator`, `IsStaff`, `Precedence`, `FromPrecedence` |
| `ApiKeyId` | `Guid` | None | `NewRandomValue` returns a version 7 GUID |
| `CrashReportId` | `Guid` | None | `NewRandomValue` returns a version 7 GUID |
| `CrashReportFileId` | `string` | Max 128 | |
| `CrashReportSavedViewId` | `Guid` | None | |
| `CrashReportUrl` | `string` | Max 2048 | `From(Uri)` |
| `CrashReportVersion` | `byte` | None | |
| `EventId` | `Guid` | None | `NewRandomValue` returns a version 7 GUID |
| `ExceptionTypeId` | `string` | Max 512 | `None` (empty), `TryParseFromException` takes the last `Type: ...` line |
| `GameVersion` | `string` | Max 64 | See [Game and module versions](#game-and-module-versions) |
| `GitHubRepositoryId` | `string` | Max 256, lowercased by `NormalizeInput` | `None` (empty), `IsNumeric`, `TryParseUrl` returns `owner/repo` |
| `IntegrationUserId` | `string` | Max 256 | `None` ("0"), implicit from `NexusModsUserId` and `SteamUserId` |
| `ModDisplayId` | `long` | None | `None` (0) is the EF sentinel indicating the database sequence assigns the value |
| `ModId` | `Guid` | None | `None` (`Guid.Empty`) |
| `ModName` | `string` | Max 512 | `None` (empty) |
| `ModProviderFileId` | `string` | Max 64 | `Empty` |
| `ModProviderModId` | `string` | Max 64 | `None` ("0"), implicit from `NexusModsModId`, `SteamWorkshopModId`, and `GitHubRepositoryId` |
| `ModProviderUserId` | `string` | Max 256 | `None` ("0"), implicit from `NexusModsUserId` and `SteamUserId` |
| `ModuleId` | `string` | Max 256 | |
| `ModuleManifestHash` | `string` | Max 128 | |
| `ModuleVersion` | `string` | Max 64 | |
| `NexusModsApiKey` | `string` | Max 512 | `None` (empty) |
| `NexusModsArticleId` | `int` | None | `None` (0), `TryParseUrl` for `/{game}/articles/{id}` |
| `NexusModsFileId` | `int` | None | File ID within one game |
| `NexusModsModFileVersionId` | `long` | None | Global v3 file version ID, equal to the v1 `uid` |
| `NexusModsModId` | `int` | None | `None` (0), `TryParseUrl` for `/{game}/mods/{id}` |
| `NexusModsUserEMail` | `string` | Max 320 | `Empty` |
| `NexusModsUserId` | `int` | None | `None` (0), `From(uint)` with a checked cast |
| `NexusModsUserName` | `string` | Max 128 | `Empty`, `TryParseUrl` for `nexusmods.com/profile/{name}` |
| `SteamUserId` | `string` | Max 64 | `None` (empty), `TryParse` from a profile URL or OpenID 2 metadata |
| `SteamWorkshopModId` | `string` | Max 64 | `None` (empty), `TryParseUrl` |
| `WebhookDeliveryId` | `Guid` | None | `NewRandomValue` returns a version 7 GUID |
| `WebhookSubscriptionId` | `Guid` | None | |

`ApplicationRole.Precedence` ranks roles from `Anonymous` (0) to `SuperAdministrator` (4), and `FromPrecedence` maps a computed maximum back to a role. The inline `CASE` expression in SQL role aggregation must use the same ordering. [ApplicationRoleNames](../src/BUTR.Site.NexusMods.Domain.Primitives/ApplicationRoleNames.cs) holds the string constants.

The `Utils` folder defines helpers in `BUTR.Site.NexusMods.Shared.Helpers`: `TenantUtils`, `NexusModsUtils`, `SteamUtils`, `UrlHostUtils`, and `DiscordConstants`. `VogenUtils` provides reflection helpers for max length, default values, and underlying primitive types, and the Querying project uses `VogenUtils.ConvertValueObject`.

### Tenants and game domains

The site runs one tenant per game. [TenantUtils](../src/BUTR.Site.NexusMods.Domain.Primitives/Utils/TenantUtils.cs) stores each game's metadata (ID, display name, Nexus Mods game domain, Nexus Mods game ID, Steam app IDs, Steam Workshop app IDs, and GOG IDs), and `TenantId` and `NexusModsGameDomain` build their instances from those constants.

- `TenantId.Values` enumerates the enabled tenants (currently all five games). The server uses it to validate the tenant header, schedule per-tenant jobs, and seed `tenant.tenant`.
- `PublicValues` yields only `Bannerlord`; `TenantAccessMiddleware` checks `IsPublic()` and the staff role for non-public tenants.
- `TenantId.None` means "no tenant" and disables the tenant filter in global jobs.
- `TenantId.Error` (255) marks an unset or unparsed tenant, and `UnitOfWorkFactory` refuses to create a unit of work for it.

`NexusModsGameDomain.Values` must stay in sync with `TenantId.Values`, because a live tenant without a matching game domain (or vice versa) silently breaks URL attribution and domain-to-tenant lookups. [NexusModsGameDomainMirrorTests](../src/BUTR.Site.NexusMods.Server.Tests/NexusModsGameDomainMirrorTests.cs) enforces this invariant with two checks:

1. `TenantId.Values` mapped through `ToGameDomain()` equals `NexusModsGameDomain.Values` after an ordinal sort.
2. Each game domain maps to an enabled tenant and back to itself.

To disable a tenant, remove its `yield return` line from both `Values` lists. Because `TenantEntityConfiguration` seeds `tenant.tenant` from `TenantId.Values`, changing the list requires a new EF migration.

### Persistence and serialization registration

EF Core does not discover Vogen converters automatically. [VogenEfCoreConverters.cs](../src/BUTR.Site.NexusMods.Server.Persistence/Extensions/VogenEfCoreConverters.cs) registers one `[EfCoreConverter<T>]` attribute per primitive used in a database column, and `BaseAppDbContext.ConfigureConventions` calls `RegisterAllInVogenEfCoreConverters()`. Any new primitive mapped to a column needs an attribute entry there. `ConfigureConventions` also registers the nullable forms of `ModProviderModId`, `ModId`, `AppUserId`, `NexusModsModId`, `SteamWorkshopModId`, and `IntegrationUserId` individually. `NexusModsApiKey`, `NexusModsGameDomain`, and `NexusModsModFileVersionId` have no converter attribute because no entity maps them to a column.

`ConfigureConventions` applies the `natural` collation to most string primitives (such as `GameVersion`, `ModuleId`, and `ModuleVersion`) so SQL sorts them in the same order as `NaturalStringComparer`.

Because the `System.Text.Json` contexts rely on source generation, metadata is emitted only for reachable types. Vogen converters look up their underlying primitive type in the context at runtime, so any context that reads Vogen values must declare those underlying types explicitly:

- The Application and Server `SerializerContext` classes declare `[JsonSerializable(typeof(byte))]`.
- The Nexus Mods v1 client context declares `int`, `long`, and `string`.

A missing entry fails only at runtime with `NotSupportedException`; `NexusModsApiClientTests` round-trips payloads to catch omissions.

### Game and module versions

`GameVersion` and `ModuleVersion` are opaque strings validated only for a 64-character maximum length in `Domain.Primitives`:

- Crash report readers in `BUTR.Site.NexusMods.Server.CrashReport.v13` and `.v14` pass the raw report value directly to `GameVersion.From(report.Metadata.GameVersion)`.
- SQL sorts them with the `natural` collation and C# sorts them with `NaturalStringComparer`, placing `v1.2.9` before `v1.2.11`.
- Game-specific version parsing belongs to the Application layer. `BannerlordModuleManifestParser` rejects a `SubModule.xml` when `ApplicationVersion.TryParse` fails on the raw `Version` attribute; without that check, `ModuleInfoExtended.FromXml` falls back to `ApplicationVersion.Empty` and would record a broken manifest as a release with an empty version.

See [mods-and-providers.md](mods-and-providers.md) for manifest parsing details per game.

## Identity equality source generator

[IdentityEqualityGenerator](../src/BUTR.Site.NexusMods.Domain.SourceGenerator/IdentityEqualityGenerator.cs) is an incremental Roslyn generator referenced by the Domain project as an analyzer. For each `partial` class, it collects instance properties and fields marked `[IsIdentity]` across the class and its base types, then generates:

- `IEquatable<T>` (when not already implemented).
- `Equals(T?)`, comparing each identity member with `EqualityComparer<T>.Default` (`virtual` when the class is not sealed).
- `Equals(object?)`, `GetHashCode()` using `HashCode`, and the `==` and `!=` operators.

The generator skips classes with no identity members as well as classes that already override `Equals` or `GetHashCode`, implement `IEquatable<T>`, or define `operator ==`. For generated types, two instances with identical identity values compare equal. The generator processes each type symbol once because emitting a duplicate file name through `AddSource` would discard all generated output and revert every entity to reference equality.

## UserRef

[UserRef](../src/BUTR.Site.NexusMods.Application/UserRef.cs) lives in the Application project and models a staff-supplied user reference as a closed union of two sealed records:

- `UserRef.Site(AppUserId Id)` identifies a site account.
- `UserRef.Integration(IntegrationType Type, IntegrationUserId UserId)` identifies a provider identity that the handler resolves to an account.

`UserRef.From(type, userId)` returns `Site` (parsing `userId` as an `AppUserId`) when `type` is `IntegrationType.None`, and returns `Integration` for any other type.
