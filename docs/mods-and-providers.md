# Mods, mod providers, and module manifests

The site tracks mods published on external providers, reads the module manifests inside their files, and records which module IDs each mod ships. Crash report visibility and "distributed by others" warnings both rely on this data. For crash report ingestion and diagnostics, see [crash-reports.md](crash-reports.md).

This document covers the provider-neutral mod model, the Nexus Mods and Steam Workshop sync pipelines, GOG integration status, per-tenant manifest parsers, and the steps required to enable a new tenant or add a new provider. See [architecture.md](architecture.md) for the overall layer structure and [domain.md](domain.md) for the complete entity model.

## Contents

- [Core terms](#core-terms)
- [Application-layer helpers](#application-layer-helpers)
- [Domain entities and tables](#domain-entities-and-tables)
- [Links between users and mods](#links-between-users-and-mods)
- [Exposed modules and "distributed by others"](#exposed-modules-and-distributed-by-others)
- [Shared scan logic](#shared-scan-logic)
- [Nexus Mods](#nexus-mods)
- [Steam Workshop](#steam-workshop)
- [GOG](#gog)
- [Module manifests](#module-manifests)
- [Controllers and frontend](#controllers-and-frontend)
- [Add a tenant](#add-a-tenant)
- [Add a mod provider](#add-a-mod-provider)

## Core terms

| Term | Meaning in code |
| --- | --- |
| Provider | A site that hosts mods. [`ModProviderType`](../src/BUTR.Site.NexusMods.Domain/Enums/ModProviderType.cs) defines `NexusModsMod` (1), `SteamWorkshopItem` (2), and `GitHubRepository` (3). |
| Listing | One mod page on a single provider, keyed by tenant, provider, and provider mod ID (`ModListingEntity`). |
| Mod | The site's own grouping of listings, which can span multiple providers (`ModEntity`). |
| Module | A module ID declared in a manifest, such as the `Id` element in Bannerlord's `SubModule.xml` (`ModuleEntity`). |
| Release | A module ID and version extracted from a specific provider file (`ModToReleaseEntity`). |
| Exposure | A module ID discovered by a scanner inside a listing's files, stored as a `ModLinkedModuleEntity` row with link type `ByUnverifiedFileExposure`. |

A listing can exist without a parent mod. Scanners create listings in an ungrouped state (`ModId` is null, link type `BySystem`), and a listing joins a mod only when a user or staff member links it.

Most providers allow at most one listing per mod. [`ModProviderTypeExtensions.AllowsMultiplePerMod`](../src/BUTR.Site.NexusMods.Domain/Enums/ModProviderTypeExtensions.cs) returns true only for `SteamWorkshopItem`, and `ModEntity.MergeFrom` rejects any merge that would place two listings from a single-listing provider into the same mod.

## Application-layer helpers

Provider-neutral logic lives in the [`Mod`](../src/BUTR.Site.NexusMods.Application/Mod) folder as internal static classes named after domain concepts rather than generic "persister" or "upserter" services. Each class groups a focused set of operations on its concept.

| Static class | Responsibility |
| --- | --- |
| [`ModProcessing`](../src/BUTR.Site.NexusMods.Application/Mod/ModProcessing.cs) | Shared scan loop used by the Nexus Mods and Steam processors: runs items in parallel, checks whether a mod may have new files, writes releases and exposures, records processed files, and triggers new-exposure notifications. |
| [`ModListings`](../src/BUTR.Site.NexusMods.Application/Mod/ModListings.cs) | Retrieves or creates a listing. `UpsertAndLinkAsync` also records ownership links for bulk import commands. |
| [`ModProviderInfo`](../src/BUTR.Site.NexusMods.Application/Mod/ModProviderInfo.cs) | Upserts the provider-side author (`ModProviderUserEntity`) and its link to a listing during scans. |
| [`ModGrouping`](../src/BUTR.Site.NexusMods.Application/Mod/ModGrouping.cs) | `EnsureMod` creates a parent mod for an ungrouped listing. |
| [`ModOwnership`](../src/BUTR.Site.NexusMods.Application/Mod/ModOwnership.cs) | Checks whether a user owns a mod and throws `AccessDeniedException` for non-owners who are not staff. |
| [`ModDetach`](../src/BUTR.Site.NexusMods.Application/Mod/ModDetach.cs) | Identifies owned listings that share a mod with listings the user does not own; used by the integration detach preview and command. |
| [`ModDisconnect`](../src/BUTR.Site.NexusMods.Application/Mod/ModDisconnect.cs) | Computes which listings to ungroup and which mods to delete when a user disconnects an integration. |

Under `ModOwnership.OwnsAsync`, a user owns a mod if they hold an `AppUserLinkedModEntity` row with link type `ByAPIConfirmation`, or if any listing in the mod is linked to one of their connected integrations.

By convention, `Services` folders contain only types resolved by dependency injection. [`Mod/Services`](../src/BUTR.Site.NexusMods.Application/Mod/Services) holds `IModListingVerifier` and `ModListingVerifierResolver`, which resolves the verifier keyed by `ModProviderType` in `Registrations.cs`. In the `Shared` folder, [`UserModAccess`](../src/BUTR.Site.NexusMods.Application/Shared/UserModAccess.cs) determines which mods and modules a user can access and is shared by mod queries and crash report visibility checks.

## Domain entities and tables

Table mappings are defined in [`Server.Persistence/Configurations`](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations). See [domain.md](domain.md) and [persistence.md](persistence.md) for full schemas and relationships.

| Entity | Table | Holds |
| --- | --- | --- |
| `ModEntity` | `mod.mod` | The site's mod record, name, and display ID. |
| `ModListingEntity` | `mod.mod_listing` | A single provider listing, its optional `ModId`, and its `ModListingLinkType`. |
| `ModLinkedModuleEntity` | `mod.mod_linked_module` | Listing-to-module links (`ByStaff` or `ByUnverifiedFileExposure`). |
| `ModToReleaseEntity` | `mod.mod_to_release` | A module version found in a provider file, storing both generic and full manifests as JSON. |
| `ModProcessedFileEntity` | `mod.mod_processed_file` | Scan state per provider file: status, module count, attempt count, and processed timestamp. |
| `ModProviderUserEntity` | `mod.mod_user` | Author account on an external provider. |
| `ModProviderUserLinkedModEntity` | `mod.mod_user_linked_mod` | Link between a provider author and a listing. |
| `ModuleEntity` | `module.module` | Known module IDs per tenant. |
| `AppUserLinkedModEntity` | `user.user_linked_mod` | Direct site user to mod links (`ByStaff` or `ByAPIConfirmation`). |
| `AppUserLinkedModuleEntity` | `user.user_linked_module` | Direct site user to module ID links. |
| `IntegrationLinkedListingEntity` | `user.integration_linked_listing` | Links between a connected external account (Nexus Mods, Steam, or GitHub) and a listing. |
| `AppUserToOwnedTenantEntity` | `user.user_owned_tenant` | Games owned by a user's linked external account. |

`ModFileProcessStatus` defines four states: `NoModules`, `HasModules`, `Failed`, and `Deferred`. `Deferred` indicates that the provider does not yet have a downloadable form of the file ready.

## Links between users and mods

### Self-service links

Authors link their listings from the Mods screen via `LinkListingToUserCommand`. The command delegates verification to the provider's `IModListingVerifier`, registered as a keyed service per provider in [Registrations.cs](../src/BUTR.Site.NexusMods.Application/Registrations.cs).

| Verifier | Ownership check |
| --- | --- |
| `NexusModsModListingVerifier` | Fetches the mod with the caller's Nexus Mods API key and compares `user.member_id` against the caller's Nexus Mods user ID. |
| `SteamModListingVerifier` | Fetches the workshop item, checks that its app ID belongs to the current tenant, and compares the item owner against the caller's Steam ID. |
| `GitHubModListingVerifier` | Reads the repository with the caller's GitHub token, verifies `CanManage`, and returns the numeric repository ID as the canonical ID. |

The caller must already have a linked account matching `ModProviderType.ToIntegrationType`; otherwise the command returns `"Link your ... account first"`. When verified, the command creates the listing if needed, marks it `ByAPIConfirmation`, ensures a parent mod exists, and stores ownership in `IntegrationLinkedListingEntity`. Attaching ownership to the integration rather than directly to the user ensures those ownership rows cascade away automatically if the integration is disconnected.

Two bulk import commands link all mods owned by the caller on a provider:

- `ImportAllNexusModsModsCommand` pages through the caller's mods via the v2 GraphQL client in batches of 50.
- `ImportAllSteamWorkshopsCommand` fetches the caller's workshop items for every Steam Workshop app ID configured on the tenant.

Both commands delegate persistence to `ModListings.UpsertAndLinkAsync`. There is no allowlist for mod links, and nothing automatically links mods from the `Url` field of a Bannerlord `SubModule.xml` (the Bannerlord parser only copies that field into the generic manifest).

### Mod editing

Owners and tenant staff can edit mods using the commands listed below, all guarded by `ModOwnership.RequireOwnershipOrStaffAsync`. `AddListingToModCommand` also runs verification on the new listing: if the caller owns the listing, its link type is `ByAPIConfirmation`; if a staff member adds a listing they do not own, it is stored as `ByStaff`.

### Staff links in the link manager

Administrators and moderators manage manual links from the Link Manager screen. `AddUserModLinkCommand` takes a `UserRef` and links a scanner-known listing to either a site user (`AppUserLinkedModEntity` with `ByStaff`) or a connected integration (`IntegrationLinkedListingEntity` with `ByStaff`).

`AddModToModuleCommand` creates a `ByStaff` link between a listing and a module ID. `GetManualLinksPaginatedQuery` combines manual links from all three tables into one unified view categorized by `ManualLinkKind`: `UserMod`, `UserModule`, and `ModModule`.

### Commands

| Command | Purpose | Caller |
| --- | --- | --- |
| `LinkListingToUserCommand` | Verify ownership and link one listing to the caller. | `POST api/v1/user/mods/{provider}/{**id}` |
| `ImportAllNexusModsModsCommand` | Link every Nexus Mods mod owned by the caller for the current game. | `POST api/v1/user/mods/import/{provider}` |
| `ImportAllSteamWorkshopsCommand` | Link every Steam Workshop item owned by the caller for the current game. | `POST api/v1/user/mods/import/{provider}` and `POST api/v1/SteamWorkshop` |
| `UnlinkModFromUserCommand` | Remove all of the caller's links to a mod. | `DELETE api/v1/user/mods/{modId}` |
| `RenameModCommand` | Rename a mod (validated against `ModName.MaxLength`). | `POST api/v1/user/mods/{modId}/rename` |
| `AddListingToModCommand` | Add a provider listing to an existing mod. | `POST api/v1/user/mods/{modId}/sources/{provider}/{**id}` |
| `RemoveListingFromModCommand` | Ungroup a listing from a mod. | `DELETE api/v1/user/mods/{modId}/sources/{provider}/{**id}` |
| `MergeModsCommand` | Move all listings from one mod into another (non-staff must own both). | `POST api/v1/user/mods/{modId}/merge/{targetModId}` |
| `SplitModListingCommand` | Move one listing into a new mod. | `POST api/v1/user/mods/{modId}/split/{provider}/{**id}` |
| `AddUserModLinkCommand` | Create a staff link from a user or linked account to a listing. | `POST api/v1/LinkManager/user-to-mod` |
| `RemoveUserModLinkCommand` | Remove a staff or API link between a user and a mod. | `DELETE api/v1/LinkManager/user-to-mod` |
| `AddModToModuleCommand` | Create a staff link from a listing to a module ID. | `POST api/v1/ModToModule` |
| `RemoveModFromModuleCommand` | Remove a `ByStaff` listing-to-module link. | `DELETE api/v1/ModToModule` |

### Queries

| Query | Purpose | Caller |
| --- | --- | --- |
| `GetUserModsPaginatedQuery` | Returns the caller's mods with sources, modules, shared users, and 30-day crash report counts. | `GET api/v1/user/mods/paginated` |
| `GetModMergeTargetsQuery` | Returns mods owned by the caller that can be merged into without a provider conflict. | `GET api/v1/user/mods/{modId}/merge-targets` |
| `GetModsDistributedByOthersPaginatedQuery` | Returns listings not owned by the caller that ship module IDs the caller uses. | `GET api/v1/user/mods/distributed-by-others` |
| `GetModsToModulesByUnverifiedFileExposurePaginatedQuery` | Returns exposed module IDs grouped by listing. | `GET api/v1/ModToModule/ExposedPaginated` |
| `GetLinkedModulesByModPaginatedQuery` | Returns listing-to-module links grouped by listing for a provider and link type. | `GET api/v1/Mods/PaginatedModulesByMod` |
| `GetLinkedModByModulePaginatedQuery` | Returns listing-to-module links grouped by module. | `GET api/v1/Mods/PaginatedModByModuleModel` |
| `GetModsForModuleQuery` | Returns the mods linked to one module id over every provider and link type, `ByStaff` first, then the oldest link, at most 20 with the total; each with its page URL and listing name. | `GET api/v1/Mods/ByModule`, MCP `find_mods_for_module` |
| `GetModReleasesQuery` | Returns releases for a listing, optionally filtered by module, ordered by upload time. | `GET api/v1/Mods/Releases` |
| `GetManualLinksPaginatedQuery` | Returns all manual links, newest first. | `GET api/v1/LinkManager/Paginated` |
| `GetRawModQuery` | Returns the name and ID of a Nexus Mods mod owned by the caller. | `GET api/v1/NexusModsMod/Raws` |

Paginated queries derive from `PagingQuery<T>` and accept Sieve-style filters, sorts, page numbers, and page sizes. See [server-api.md](server-api.md) for the paging contract and controller definitions.

## Exposed modules and "distributed by others"

When scanners extract a module ID from a file, `ModProcessing.AddReleaseAsync` writes both the release row and an exposure link on the listing in a single call. Because shipping a file is not proof of authorship, these links are tagged `ByUnverifiedFileExposure`.

`GetModsDistributedByOthersPaginatedQuery` uses these exposures to alert authors when other listings bundle their modules. It collects every module ID associated with the user (through owned mods and direct module links) and returns listings owned by other users that expose any of those IDs, checking Nexus Mods and Steam Workshop listings by default.

When a scan finds a module ID that a listing has not previously exposed, `ModProcessing.NotifyNewExposuresAsync` invokes `IModuleDistributionNotifier`. The notifier locates users associated with that module ID who do not own the scanned listing and sends them a `ModuleIdDistributedByAnotherAuthor` notification.

## Shared scan logic

Both the Nexus Mods and Steam Workshop scanners share core execution rules from `ModProcessing`:

- **Parallel execution and run aborts**: `RunAsync` processes items via `Parallel.ForEachAsync` up to a configured concurrency limit. If an exception matches the processor's `StopsRun` predicate, the entire run aborts (`ParsingUnavailableException` for both processors, plus `SteamDepotUnavailableException` for Steam).
- **Change detection**: `MayHaveUnprocessedFiles` returns true when a mod has pending retries, has never been processed, or has an upload newer than the previous pass. A one-hour `ListingSlack` absorbs clock skew between provider timestamps and the server.
- **Retry accounting**: `RecordProcessedFileAsync` increments `AttemptCount` atomically inside the database update so that a stale read can at most cause one extra retry and never reset a retired file. Failed files remain pending until they reach `MaxFailedAttempts` (3 in both processors).
- **Deferred files**: Processors record deferred files without incrementing the attempt count, leaving them pending without failing the run.

## Nexus Mods

### API clients

Each Nexus Mods HTTP client is registered as a typed `HttpClient` in [Registrations.cs](../src/BUTR.Site.NexusMods.Application/Registrations.cs).

| Client | Base address | Purpose |
| --- | --- | --- |
| [`NexusModsApiClient`](../src/BUTR.Site.NexusMods.Application/NexusMods/HttpClients/NexusModsApiClient.cs) | `https://api.nexusmods.com/` (v1 REST) | API key validation, mod details, `updated.json` (day, week, or month), and signed download links for original uploads. |
| [`NexusModsApiV2Client`](../src/BUTR.Site.NexusMods.Application/NexusMods/HttpClients/NexusModsApiV2Client.cs) | `https://api.nexusmods.com/v2/` (GraphQL) | `UserMods` query used by the bulk import command. |
| [`NexusModsApiV3Client`](../src/BUTR.Site.NexusMods.Application/NexusMods/HttpClients/NexusModsApiV3Client.cs) | `https://api.nexusmods.com/v3/` (REST) | Batch mod status (up to 2000 per call), mod files, file versions, and repacked download links. |
| [`NexusModsUserClient`](../src/BUTR.Site.NexusMods.Application/NexusMods/HttpClients/NexusModsUserClient.cs) | `https://users.nexusmods.com/` | OAuth sign-in and token handling (see [authentication.md](authentication.md)). |

The v3 API identifies each mod with a composite UID calculated by `ToCompositeUid` as `(gameId << 32) | modId` (verified for Bannerlord in `NexusModsApiV3ClientTests`). The server pulls mod metadata, file lists, file versions, and archives, but never fetches articles; a `NexusModsArticleId` primitive exists in the domain, though no client reads articles.

### Rate limits, caching, and API keys

Every client enforces a `TimeLimiter` cap of 30 requests per second. The v1 client also inspects `X-RL-*` headers after each response: while daily quota remains, only the per-second limit applies; once `X-RL-Daily-Remaining` reaches 0, it adds the hourly limit, and if the hourly quota is also exhausted, a `BlockUntilDateConstraint` pauses calls until `X-RL-Hourly-Reset`.

The v1 client caches GET responses in `IDistributedCache` for 5 minutes and key validations for 1 minute, using a SHA-512 hash of the API key in the cache key rather than the raw key. A per-cache-key semaphore prevents concurrent callers from issuing duplicate upstream requests. For transient retries, the v2, v3, and users clients use the shared Polly policy (decorrelated jitter, 5 retries), whereas the v1 client registration has no retry policy.

Background scanners authenticate with a single server API key configured at `NexusMods:ApiKey` ([`NexusModsOptions`](../src/BUTR.Site.NexusMods.Application/NexusModsMod/Options/NexusModsOptions.cs); see [configuration.md](configuration.md)). Because the v1 download link endpoint requires Nexus Mods Premium, this server key must belong to a premium account.

User-facing operations (the listing verifier, the import command, and `GetRawModQuery`) use the caller's own key from their linked Nexus Mods integration. When one of these calls fails, `NexusModsApiKeyRevalidator.CheckAfterFailureAsync` revalidates the key and updates its status on the integration. Periodically, `NexusModsIntegrationHealthValidator` checks stored API keys and OAuth tokens as part of the integration health job.

### Sync jobs

Three Quartz jobs in [`Server/Jobs`](../src/BUTR.Site.NexusMods.Server/Jobs) drive Nexus Mods synchronization, each running once per tenant (see [eventing-and-jobs.md](eventing-and-jobs.md) for schedules).

| Job | Command | Scope |
| --- | --- | --- |
| `NexusModsModFileUpdatesProcessorJob` | `ProcessUpdatedModsCommand` | Mods with a file uploaded in the last 7 days (`updated.json?period=1w`). |
| `NexusModsModFileProcessorJob` | `ProcessModsCommand` | Mods updated in the last month, followed by a full walk of the mod ID space. |
| `NexusModsModFileSampleProcessorJob` | `ProcessModsSampleCommand` | A limited sample of published mods from the first 10 windows of 2000 IDs. |

`ProcessModsCommand` starts by fetching the one-month `updated.json` feed and aborts if that request fails, avoiding a blind full walk that would otherwise cost one listing call per mod. It then walks mod IDs in windows of 2000 against the v3 batch status endpoint, skipping anything not in the `Published` state and halting after 35 consecutive IDs omitted from the response. While processing 4 mods in parallel from the current window, it prefetches the next window.

Both update and full-walk commands filter out unpublished mods before requesting files, because `updated.json` includes unpublished entries whose file endpoints return 403 until publication.

```mermaid
flowchart TD
    J[Quartz job per tenant] --> C{Command}
    C -->|ProcessUpdatedModsCommand| U[updated.json for one week]
    C -->|ProcessModsCommand| M[updated.json for one month, then id walk]
    U --> S[v3 mods/batch keeps Published mods]
    M --> S
    S --> P[NexusModsModProcessor.ProcessModAsync]
    P --> G{MayHaveUnprocessedFiles}
    G -->|no| K[Skipped, no API call]
    G -->|yes| F[v3 mod files and versions]
    F --> X[NexusModsModFileParser]
    X --> R[repacked zip from v3 download-repacked]
    X --> O[original upload from v1 download_link]
    R --> MP[IParsingClient: parsing service or in-process]
    O --> MP
    MP --> V[ModParseResults checks the answer]
    V --> DB[mod_to_release, mod_linked_module, mod_processed_file]
    DB --> N[IModuleDistributionNotifier]
```

### Mod processor

[`NexusModsModProcessor`](../src/BUTR.Site.NexusMods.Application/NexusModsMod/Services/NexusModsModProcessor.cs) processes a single mod in seven steps:

1. Maps the tenant to a manifest format via `ManifestFormats.FromTenant`, returning `NotFound` if the tenant has none.
2. Loads the mod's processed-file history, placing settled files and files with existing releases into a skip set.
3. Returns `Skipped` immediately if the `updated.json` timestamp shows no new uploads.
4. Lists active mod files from v3 and queries file versions only for files uploaded after the last pass.
5. Reads mod metadata from v1 and upserts the listing and its author via `ModProviderInfo.UpsertNexusModsAsync`.
6. Sends the remaining unprocessed files to `NexusModsModFileParser`.
7. Within a single transaction, writes extracted releases, records file outcomes, and dispatches new-exposure notifications.

If listing versions for a mod file fails, the processor leaves the previous pass timestamp unchanged so the next run retries that file.

### File parser and archive reader

[`NexusModsModFileParser`](../src/BUTR.Site.NexusMods.Application/NexusModsMod/Services/NexusModsModFileParser.cs) obtains signed download URLs from Nexus Mods and decides the outcome of each file without downloading archive bytes in the server process. Instead, it sends a `NexusModsParseRequest` (manifest format, source, and links) to [`IParsingClient`](../src/BUTR.Site.NexusMods.Application/ModuleManifests/Services/IParsingClient.cs), which delegates to the isolated parsing service when `Parsing:Endpoint` is configured or runs the same library in process otherwise (see [deployment.md](deployment.md#parsing-service) for container isolation, timeouts, and retry mechanics).

On the parsing side, [`NexusModsArchiveReader`](../src/BUTR.Site.NexusMods.Parsing/NexusMods/NexusModsArchiveReader.cs) streams archives on demand through [`HttpRangeStream`](../src/BUTR.Site.NexusMods.Parsing/NexusMods/HttpRangeStream.cs) over HTTP byte ranges rather than downloading whole archives, reading only entries accepted by the manifest parser. Because parsing output is untrusted, [`ModParseResults`](../src/BUTR.Site.NexusMods.Application/ModuleManifests/ModParseResults.cs) revalidates every returned manifest before the server persists it.

For each file, the parser tries up to two download sources in order:

1. **Repacked archive**: calls `POST mod-file-versions/{id}/download-repacked` for a signed URL. Because the repacker always outputs a zip archive with a predictable layout, the reader prefetches the last 1 MB in one request to cover the zip central directory.
2. **Original upload**: used only when the repacked archive is missing or is not a valid zip. The parser queries v1 `download_link.json` for mirror URLs, places the `cf-files` CDN mirror first, and opens any format supported by SharpCompress. Solid RAR archives must be decoded sequentially with a 5 MB window, and RAR and 7z entries also use a 5 MB window, which is why the repacked zip is always preferred.

When reading entries from an archive, the reader enforces these rules:

- Directories and paths rejected by `IsManifestFile` are skipped.
- Entries larger than the parser's `EntryLimits.MaxSize` are skipped and reported as errors.
- Accepted entries are passed to `ModuleManifestParsing.Parse`, which enforces `EntryLimits` (see [Parser contract](#parser-contract)).
- Any transient stream read failure or exceeded per-file budget settles the whole file, even if the manifest parser caught the exception.
- `ManifestParseBudget` caps each file at 2000 manifest entries, 1 GB of entry bytes, and 5 minutes of parse time.
- Duplicate module ID and version pairs within the same file are deduplicated.

When neither source yields a readable archive, the file parser classifies the outcome as follows:

| Condition | Outcome |
| --- | --- |
| Upstream request timed out, failed on the network, or returned 408, 429, or 5xx. | Deferred; no attempt recorded. |
| Parsing service is unreachable or returns 408, 429, or 5xx (`ParsingUnavailableException`). | Run stops; nothing recorded for the file. |
| Parsing service connection drops again after its retry, exceeds `Parsing:Timeout`, or returns a 4xx or invalid response (`ParsingInterruptedException` and others). | Failed. See [deployment.md](deployment.md#parsing-service) for retry behavior. |
| Repacked archive endpoint returns any status other than 404. | Failed. |
| Repacked archive returns 404 and the upload is younger than `RepackGracePeriod` (default 12 hours). | Deferred quietly. |
| Repacked archive returns 404 and the upload is between `RepackGracePeriod` and `RepackWaitLimit` (default 24 hours). | Deferred with a "lagging" message. |
| Upload is older than `RepackWaitLimit` and the filename has an archive extension. | Failed. |
| Upload is older than `RepackWaitLimit` and the filename has no archive extension. | `NoModules`. |
| Original upload opens but is not an archive, and the filename has no archive extension. | `NoModules`. |

The archive extension list is intentionally broad: mistaking a real archive for a non-archive permanently settles it as `NoModules`, whereas treating a non-archive as an archive only spends the normal retry budget. `NexusModsOptionsValidator` requires `RepackWaitLimit` to be greater than `RepackGracePeriod`.

## Steam Workshop

### Steam clients and depot grants

| Client | Purpose |
| --- | --- |
| [`SteamAPIClient`](../src/BUTR.Site.NexusMods.Application/Steam/HttpClients/SteamAPIClient.cs) | Steam Web API (`https://api.steampowered.com/`): reads player summaries, item details (`GetPublishedFileDetails`), all items for an app (`QueryFiles`), a user's items (`GetUserFiles`), and owned games (`GetOwnedGames`). |
| [`SteamCommunityClient`](../src/BUTR.Site.NexusMods.Application/Steam/HttpClients/SteamCommunityClient.cs) | Verifies Steam OpenID assertions (see [authentication.md](authentication.md)). |
| [`SteamDepotClient`](../src/BUTR.Site.NexusMods.Application/Steam/Services/SteamDepotClient.cs) | Singleton SteamKit2 session that issues short-lived depot grants for workshop content without downloading content itself. |

The Web API key is configured at `SteamAPI:APIKey` ([`SteamAPIOptions`](../src/BUTR.Site.NexusMods.Application/Steam/Options/SteamAPIOptions.cs)). The depot session uses `Username`, `Password`, `RefreshTokenPath`, and `LoginId` in the `SteamDepot` section ([`SteamDepotOptions`](../src/BUTR.Site.NexusMods.Application/Steam/Options/SteamDepotOptions.cs)). When multiple environments share one Steam account, each deployment must use a distinct `LoginId`.

`SteamDepotClient.GetWorkshopGrantAsync` signs in and returns a [`SteamDepotGrant`](../src/BUTR.Site.NexusMods.Application/Steam/Models/SteamDepotGrant.cs) containing the depot ID, manifest ID, manifest request code, depot key, and HTTPS content servers. Because manifest request codes expire within minutes, the item processor requests a fresh grant immediately before parsing and never persists it. If no content server serves the app over HTTPS, the client throws `SteamDepotUnavailableException`. After a failed sign-in, it backs off for 15 minutes and throws `SteamDepotUnavailableException` to callers in the meantime.

The processor forwards the grant and manifest format to `IParsingClient` as a `SteamWorkshopParseRequest`. On the parsing side, [`SteamDepotReader`](../src/BUTR.Site.NexusMods.Parsing/SteamWorkshop/SteamDepotReader.cs) downloads the depot manifest without requiring a Steam session, then fetches only files matching `IsManifestFile` within `EntryLimits.MaxSize` chunk by chunk, trying up to 3 CDN servers per step. Any failed download or exceeded budget fails the entire item and discards partial data.

### Workshop item processing

[`SteamWorkshopItemProcessor`](../src/BUTR.Site.NexusMods.Application/SteamWorkshop/Services/SteamWorkshopItemProcessor.cs) uses each item's SteamPipe content manifest ID (which changes on every update) as the file ID, skipping legacy UGC items that lack one.

`IsEnabled` requires three conditions: the tenant has Steam Workshop app IDs, the tenant has a manifest format in `ManifestFormats.FromTenant`, and `SteamDepot` has a configured username and password. Valheim and Stardew Valley have no workshop app IDs and are skipped; Terraria scans the tModLoader app (`1281930`).

Unless `force` is set, the processor skips files that already have a final status or recorded releases. `SteamDepotUnavailableException` and `ParsingUnavailableException` pass through without recording a file failure and abort the run, preventing session or service outages from burning per-item retry budgets.

| Job | Command | Scope |
| --- | --- | --- |
| `SteamWorkshopItemUpdatesProcessorJob` | `ProcessUpdatedSteamWorkshopItemsCommand` | Items updated in the last 7 days. |
| `SteamWorkshopItemProcessorJob` | `ProcessSteamWorkshopItemsCommand` | All items for each configured app, followed by known listings omitted from the app listing, skipping settled files. |
| `SteamWorkshopItemReprocessorJob` | `ReprocessSteamWorkshopItemsCommand` | Same item set as above with `force: true`, upserting releases. |
| `SteamWorkshopItemSampleProcessorJob` | `ProcessSteamWorkshopItemsSampleCommand` | A limited sample of items. |

Steam commands process 2 items in parallel. A listing error stops only that app's listing and is reported alongside item failures. Steam items are never deferred.

### Game ownership

When a user links a Steam account, `SteamOwnershipService.GetOwnedTenantsAsync` queries `GetOwnedGames` against each tenant's game app IDs (`TenantUtils.FromTenantToSteamAppIds`, not the workshop app IDs) and records ownership in `AppUserToOwnedTenantEntity`.

## GOG

The [`GOG`](../src/BUTR.Site.NexusMods.Application/GOG) folder handles GOG OAuth account linking only (see [authentication.md](authentication.md)). GOG is not a mod provider and has no `ModProviderType` value.

Although `IGOGEmbedClient.GetGamesAsync` (which reads `https://embed.gog.com/user/data/games`) and `TenantUtils.FromTenantToGOGIds` exist in the codebase, nothing calls them, so linking a GOG account does not record owned tenants.

## Module manifests

### Parser contract

Manifest parsers live in the `Parsing` library shared by the parsing service and the in-process client. [`IModuleManifestParser`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/IModuleManifestParser.cs) defines three members:

- `IsManifestFile(path)` tests whether an archive or depot path is a manifest. [`ManifestFilePath`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/ManifestFilePath.cs) compares only the filename after the last `/` or `\`, case-insensitively.
- `EntryLimits` (`ManifestEntryLimits`) controls how entries are handed to the parser: `Streamed(max)` enforces a streaming byte cap, `Buffered(max)` loads the entry into memory for parsers that need seekable streams, and `SelfBounded` passes the stream directly when the parser bounds every read itself. [`ManifestSizeLimits`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/ManifestSizeLimits.cs) sets 1 MB for text manifests and 64 MB for assemblies.
- `Parse(stream)` returns a `ModuleManifestParseResult`: success with one or more manifests, `NotAManifest`, or failure with an exception.

Callers invoke [`ModuleManifestParsing.Parse`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/ModuleManifestParsing.cs) rather than calling `Parse` directly. It enforces `EntryLimits`, converts thrown exceptions into failed results, strips NUL characters (which PostgreSQL rejects in `text` and `jsonb`), and fails any manifest with a blank module ID.

Each `ParsedModuleManifest` contains a module ID, version, generic manifest, and full manifest as `JsonDocument`. These are transferred as `ParsedManifestModel` values, revalidated on the server by [`ModParseResults`](../src/BUTR.Site.NexusMods.Application/ModuleManifests/ModParseResults.cs) (checking NUL characters, blank IDs, size, and depth limits), and persisted as JSON in `mod_to_release`.

[`LengthLimitedStream`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/LengthLimitedStream.cs) throws immediately if a read exceeds the configured byte cap, since archive entries come from untrusted uploads whose declared sizes cannot be trusted to bound decompressed output.

### Parser per tenant

[`ManifestFormats.FromTenant`](../src/BUTR.Site.NexusMods.Application/ModuleManifests/ManifestFormats.cs) maps each tenant to a `ManifestFormat`. A null mapping disables scanning so all scan commands and processors return early. The server includes the format in every parse request, and [`ModuleManifestParsers.Create`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/ModuleManifestParsers.cs) instantiates the matching parser.

| Tenant | Format | Parser | Manifest file | Entry limits | Module ID | Version |
| --- | --- | --- | --- | --- | --- | --- |
| Bannerlord | `Bannerlord` | [`BannerlordModuleManifestParser`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/BannerlordModuleManifestParser.cs) | `SubModule.xml` | streamed, 1 MB | `Module/Id` | `Module/Version`, strict (see below) |
| Rimworld | `Rimworld` | [`RimworldModuleManifestParser`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/RimworldModuleManifestParser.cs) | `About.xml` | streamed, 1 MB | `packageId` in lower case, or `name` | `modVersion`, else `0.0.0` |
| Valheim | `BepInEx` | [`BepInExModuleManifestParser`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/BepInExModuleManifestParser.cs) | any `.dll` | buffered, 64 MB | GUID of each `BepInEx.BepInPlugin` attribute | third attribute argument, else `0.0.0` |
| Terraria | `Terraria` | [`TerrariaModuleManifestParser`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/TerrariaModuleManifestParser.cs) | any `.tmod` | self-bounded | mod name from the header | header version, else `0.0.0` |
| Stardew Valley | `StardewValley` | [`StardewValleyModuleManifestParser`](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/StardewValleyModuleManifestParser.cs) | `manifest.json` | streamed, 1 MB | `UniqueID` | `Version`, else `0.0.0` |

Full manifest contents recorded by each parser:

- **Bannerlord**: serializes the entire `ModuleInfoExtended` object from `Bannerlord.ModuleManager`, and populates `IsOfficial`, singleplayer and multiplayer flags, and `Url` in the generic manifest.
- **Rimworld**: keeps all modeled `About.xml` fields (ID, name, authors, URL, description, supported versions, dependencies, load order lists, incompatibilities, and their per-version variants) and captures unknown elements in `AdditionalData`. Stray `&` characters are escaped before XML loading.
- **BepInEx**: inspects .NET assemblies using AsmResolver. Assemblies that fail to load or lack a plugin attribute return `NotAManifest`, while a single assembly can yield multiple manifests.
- **Terraria**: parses the binary `.tmod` header. Loader versions below 0.11 store name and version in a DEFLATE payload; newer files also include an `Info` entry with display name, author, homepage, description, mod references, and side. The parser reads `Info` on a best-effort basis and validates lengths before allocating buffers.
- **Stardew Valley**: accepts either a version string or the legacy object form (`MajorVersion`, `MinorVersion`, `PatchVersion`, and `Build`), allowing trailing commas and comments in the JSON.

### Bannerlord version format

`BannerlordModuleManifestParser` rejects any manifest whose `Version` fails to parse. Because `ModuleInfoExtended.FromXml` swallows parse failures and falls back to `ApplicationVersion.Empty` (which would record a broken manifest as a valid v0 release), the parser reads `Module/Version/@value` directly and validates it with `ApplicationVersion.TryParse`.

These rules match `ApplicationVersion.TryParse` in the `Bannerlord.ModuleManager` source package 6.0.249 (the project references 6.0.251):

1. The value must contain 3 or 4 dot-separated parts.
2. The first character is a type prefix: `a` (alpha), `b` (beta), `e` (early access), `v` (release), or `d` (development). Any other character yields type `Invalid`, though parsing continues.
3. The remainder of the first part and every subsequent part must be an integer or `*`.
4. The stored version uses `ToString()` on the parsed value, which drops a trailing fourth part of `0` (so `v1.2.3.0` becomes `v1.2.3`).

No repair is attempted. `ModuleManifestParserTests` verifies that `v1.2`, `1.2.3` (where `1` is consumed as the prefix, leaving the major version empty), and empty values all fail.

## Controllers and frontend

### Controllers

These controllers in [`Server/Controllers`](../src/BUTR.Site.NexusMods.Server/Controllers) expose mod and linking operations. Every endpoint requires a tenant; see [server-api.md](server-api.md) for full route and authorization details.

| Controller | Route | Access |
| --- | --- | --- |
| `UserModsController` | `api/v1/user/mods` | Signed-in users |
| `LinkManagerController` | `api/v1/LinkManager` | Administrator, Moderator |
| `ModToModuleController` | `api/v1/ModToModule` | Administrator and Moderator for writes; any signed-in user for `ExposedPaginated` |
| `ModsController` | `api/v1/Mods` | Signed-in users |
| `NexusModsModController` | `api/v1/NexusModsMod` | Signed-in users |
| `SteamWorkshopController` | `api/v1/SteamWorkshop` | Signed-in users |

### Frontend features

Feature screens live in [`src/frontend/src/features`](../src/frontend/src/features) and call the generated API client (see [frontend.md](frontend.md)).

| Feature | Screen | Endpoints and notes |
| --- | --- | --- |
| `mods` | `ModsScreen`, `LinkModCard` | `user/mods` endpoints (list, link, import, unlink, sources, merge, split, rename); `providers.ts` parses listing URLs per provider. |
| `linkManager` | `LinkManagerScreen` | `LinkManager` and `ModToModule` endpoints. |
| `exposedMods` | `ExposedModsScreen` | `ModToModule/ExposedPaginated` with mod-name autocomplete search. |
| `distributedByOthers` | `DistributedByOthersScreen` | `user/mods/distributed-by-others`. |
| `integrations` | `GogLinkPanel`, `IntegrationCallbackScreen` | Account linking (see [authentication.md](authentication.md)). |

On both the exposed modules and "distributed by others" screens, numeric search inputs query by provider mod ID, while non-numeric inputs search by listing name.

## Add a tenant

`TenantId.Values` defines five tenants, with only Bannerlord currently listed in `TenantId.PublicValues`. `TenantAccessMiddleware` returns 403 to non-staff users for any tenant outside `PublicValues`.

To add and enable a new game tenant:

1. **Register tenant metadata**: add constants and a `TenantMetadata` entry in [TenantUtils.cs](../src/BUTR.Site.NexusMods.Domain.Primitives/Utils/TenantUtils.cs) containing the game name, Nexus Mods game domain and numeric game ID, Steam app IDs, Steam Workshop app IDs, and GOG IDs.
2. **Add the tenant ID**: add a static instance to [TenantId.cs](../src/BUTR.Site.NexusMods.Domain.Primitives/TenantId.cs) and yield it from `Values`. Add it to `PublicValues` only once the tenant is ready for all users.
3. **Mirror the Nexus Mods game domain**: add a matching static instance to [NexusModsGameDomain.cs](../src/BUTR.Site.NexusMods.Domain.Primitives/NexusModsGameDomain.cs) and yield it from `Values`. [NexusModsGameDomainMirrorTests](../src/BUTR.Site.NexusMods.Server.Tests/NexusModsGameDomainMirrorTests.cs) fails if the two lists diverge.
4. **Create an EF migration**: [`TenantEntityConfiguration`](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations/TenantEntityConfiguration.cs) seeds `tenant.tenant` from `TenantId.Values` via `HasData`, so adding an ID changes the EF model (`AddRimworldTenant` shows a generated `InsertData` migration). The design-time factory targets `BaseAppDbContext`; see [persistence.md](persistence.md) and [development.md](development.md) for the migration workflow.
5. **Configure manifest scanning**: map the tenant to a `ManifestFormat` in [ManifestFormats.cs](../src/BUTR.Site.NexusMods.Application/ModuleManifests/ManifestFormats.cs) (omitting a format leaves scanning disabled). If the game needs a new manifest format, also add a value to `ManifestFormat` in [ModParseRequests.cs](../src/BUTR.Site.NexusMods.Parsing/Contracts/ModParseRequests.cs), implement `IModuleManifestParser` in the `Parsing` library, and wire it into [ModuleManifestParsers.cs](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/ModuleManifestParsers.cs). Deploy the updated parsing service image together with the server: an older parsing service rejects unknown formats with 400, which the server records as failed files.
6. **Register optional per-tenant services**: add keyed services if needed, such as `ICrashReportDiagnosticService` (currently registered only for Bannerlord; see [crash-reports.md](crash-reports.md)).
7. **Update the frontend**: add the tenant to `TENANTS` in [tenant.ts](../src/frontend/src/lib/tenant.ts) (unknown stored tenant IDs fall back to Bannerlord). For a game icon, add a 192 px WebP image to `src/frontend/public/games` and add an entry to `TENANT_ICONS`; without an image, `TenantIcon` renders a monogram from `abbr` and `color`.

Quartz job registration requires no extra work: [QuartzConfigurationExtensions.cs](../src/BUTR.Site.NexusMods.Server/Extensions/QuartzConfigurationExtensions.cs) automatically schedules every tenant job for each entry in `TenantId.Values`.

## Add a mod provider

Adding a new mod provider requires changes across the domain, application, and frontend layers:

1. **Extend the enum and migrate**: add a value to [`ModProviderType`](../src/BUTR.Site.NexusMods.Domain/Enums/ModProviderType.cs) and create an EF migration. Enum columns carry check constraints generated by `UseAllCheckConstraints` (such as `mod_provider_type BETWEEN 0 AND 3`), which must be updated in the schema.
2. **Configure provider metadata**: map the provider to its integration type in `ToIntegrationType` in [ModProviderTypeExtensions.cs](../src/BUTR.Site.NexusMods.Domain/Enums/ModProviderTypeExtensions.cs), and update `AllowsMultiplePerMod` if a single mod can hold multiple listings from this provider.
3. **Add ID conversion**: if the provider uses its own strongly typed ID, add an implicit conversion to [`ModProviderModId`](../src/BUTR.Site.NexusMods.Domain.Primitives/ModProviderModId.cs) following `NexusModsModId`, `SteamWorkshopModId`, and `GitHubRepositoryId`.
4. **Implement ownership verification**: implement `IModListingVerifier` and register it with `AddKeyedScoped<IModListingVerifier, ...>(ModProviderType....)` in [Registrations.cs](../src/BUTR.Site.NexusMods.Application/Registrations.cs). `ModListingVerifierResolver` throws for any provider without a registered verifier.
5. **Add file scanning (optional)**: write a processor using `ModProcessing` and `ModProviderInfo`, along with a command and a tenant Quartz job, following the Nexus Mods and Steam Workshop processors.
6. **Audit provider-specific filters and labels**: update `GetModsDistributedByOthersPaginatedQuery` (which defaults to checking only Nexus Mods and Steam Workshop) and `ModuleDistributionNotifier` (which currently labels every provider other than Steam Workshop as `"Nexus Mods"`).
7. **Update the frontend and API client**: add the provider to `MOD_PROVIDERS` and add a case to `sourceUrl` in [providers.ts](../src/frontend/src/features/mods/providers.ts), then regenerate the API client so `ModProviderType` includes the new value (see [frontend.md](frontend.md)).
