# Crash reports

Crash reports are the core dataset of the site. Players upload report files to a separate crash reporter service, and this server ingests each report into PostgreSQL, extracts its searchable fields, and groups reports by fingerprint so mod authors can triage them in a grid. The same ingested data feeds the statistics tables and autocomplete sets.

Related documents:

- [architecture.md](architecture.md) describes the projects and layers.
- [domain.md](domain.md) describes the entities and Vogen primitives.
- [eventing-and-jobs.md](eventing-and-jobs.md) describes the Quartz schedules and the event pipeline.
- [server-api.md](server-api.md) describes the general filter and sort grammar of the Querying project.
- [authentication.md](authentication.md) describes sessions, API keys, and roles.
- [mods-and-providers.md](mods-and-providers.md) describes mod listings and linked modules.
- [frontend.md](frontend.md) describes the React application.
- [persistence.md](persistence.md) describes the unit of work and migrations.

## Ingest

### The crash reporter service

The crash reporter is an external HTTP service accessed through [CrashReporterClient.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/HttpClients/CrashReporterClient.cs). [Registrations.cs](../src/BUTR.Site.NexusMods.Application/Registrations.cs) configures its base address from `CrashReporterOptions.Endpoint`, attaches HTTP Basic credentials from `Username` and `Password`, and applies the shared retry policy (see [configuration.md](configuration.md) for the `CrashReporter` section).

All client routes are relative to the configured endpoint and prefixed with the tenant:

| Call | Route | Use |
| --- | --- | --- |
| `GetNewCrashReportMetadatasAsync` | `POST {tenant}/getnewcrashreports` with `{ "DateTime": "<ISO 8601>" }` | Metadata of reports newer than a date |
| `GetAllFilenamesAsync` | `GET {tenant}/getallfilenames` | Every file id the service holds |
| `GetCrashReportMetadatasAsync` | `POST {tenant}/getmetadata` with a JSON array of file ids | Metadata for given file ids |
| `GetCrashReportAsync` | `GET {tenant}/{id}.html` | The HTML report (version 12 and older) |
| `GetCrashReportJsonAsync` | `GET {tenant}/{id}.json` | The JSON report (version 13 and later) |

Each metadata entry maps to a [CrashReportFileMetadata](../src/BUTR.Site.NexusMods.Application/CrashReport/Models/CrashReportFileMetadata.cs) containing the file id (`file`), crash report id (`id`), format version (`version`), and upload date (`date`). More than one file can reference the same crash report id.

Listing endpoints stream their JSON arrays through `ReadFromJsonAsAsyncEnumerable`, avoiding holding full listings in memory, and throw `HttpRequestException` on failure. Download calls return `null` on a non-success status or when a response body exceeds 8 MiB (enforced by `ReadCappedStringAsync`).

Because the crash reporter's Basic credentials are a secret, the server performs all downloads itself. When a parsing service is configured, the server forwards the untrusted, client-uploaded report content to that secret-free worker (the same worker that parses mod files; see [Parsing](#parsing-in-the-parsing-service)).

### How the server learns of a new report

The server polls the crash reporter rather than receiving push notifications. [CrashReportProcessorJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/CrashReportProcessorJob.cs) runs hourly per tenant and dispatches `ProcessCrashReportsCommand`. [ProcessCrashReportsCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Commands/ProcessCrashReports/ProcessCrashReportsCommandHandler.cs) requests metadata for the last 15 days, splits the stream into batches of 10, and passes each batch to `ICrashReportBatchedHandler`. Polling a 15-day window ensures that previously failed reports stay eligible for retries (see [Failure handling](#failure-handling)).

For full backfills, [ProcessAllCrashReportsCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Commands/ProcessAllCrashReports/ProcessAllCrashReportsCommandHandler.cs) reads every file id in chunks of 10,000, filters out ids already linked to a report or marked as non-retryable in the processed-file table, and fetches metadata for the remaining files in batches of 1,000. [CrashReportAllProcessorJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/CrashReportAllProcessorJob.cs) wraps this command with a one-day timeout, though [Program.cs](../src/BUTR.Site.NexusMods.Server/Program.cs) does not register it with Quartz.

```mermaid
flowchart TD
    Job["CrashReportProcessorJob (hourly, per tenant)"] --> Cmd["ProcessCrashReportsCommand"]
    Cmd -->|"POST {tenant}/getnewcrashreports (last 15 days)"| Client["CrashReporterClient"]
    Client -->|"batches of 10"| Handler["CrashReportBatchedHandler.HandleBatchAsync"]
    Handler --> Filter["FilterCrashReportsAsync: skip known ids and files with no retry due"]
    Filter --> Download["Download .html or .json in parallel"]
    Download -->|"POST /parse/crash-report?version=N (raw text)"| Parse["Parsing service: CrashReportReader, v13 or v14 parser"]
    Parse -->|"CrashReportParseResponse (plain data)"| Map["CrashReportParseResults: validate, map to entities"]
    Map --> Write["WriteCrashReportsToDatabaseAsync: one transaction"]
    Write -.->|"batch write throws"| OneByOne["WriteCrashReportsOneByOneAsync"]
    Write --> Event["CrashReportCreatedEvent (before commit)"]
    Event --> Search["CrashReportCreatedEventHandler: crash_report_search and group merge"]
    Event --> Log["CrashReportEventLogEventHandler: event log, webhooks, notifications"]
```

### Batch handling

[CrashReportBatchedHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Services/CrashReportBatchedHandler.cs) processes each batch in three stages:

1. **Filter (`FilterCrashReportsAsync`)**: Deduplicates crash report ids within the batch and queries existing report ids, file links, and processed-file rows. A report is downloaded only when its id is not in the database and its file is not terminal (`CrashReportProcessedFileEntity.IsRetryDue` returns true). This stage also prepares new file links and marks a file as a duplicate when the database already links its report id to another file.
2. **Download and parse (`DownloadAndParseCrashReportAsync`)**: Runs in `Parallel.ForEachAsync` with parallelism capped at half the processor count (minimum 1). Before parsing, it builds the report URL (`{Endpoint}/{fileId}` for Bannerlord; `{Endpoint}/{tenant}/{fileId}` for other tenants). Newer versions download JSON. Version 12 and older try the JSON first and fall back to the HTML: since 2026-11-24 the crash reporter converts legacy uploads to JSON and serves an HTML rendered from that JSON, in a layout (`Stacktrace:` instead of `CallStack:`, a different module list) from which the legacy HTML parser reads no call stack and one module. Older legacy reports have only their original HTML, so their JSON request returns 404. The handler submits the raw content to `IParsingClient.ParseCrashReportAsync` as ingest work and maps the response with `CrashReportParseResults.ToEntity`. NUL cleanup runs on the parsing side (see [Parsing](#parsing-in-the-parsing-service)).
3. **Persist (`WriteCrashReportsToDatabaseAsync`)**: Writes reports, metadata, file links, modules, exceptions, new links, and processed-file rows in a single transaction using `AddOrIgnoreRangeAsync`. It updates existing processed-file rows with `AddOrUpdateAsync`, deletes processed-file rows for files that succeeded, and deduplicates module manifests sharing a `ManifestHash` to one shared instance so each manifest is written once per batch.

The small batch size, parallelism cap, and 8 MiB download cap bound per-run load. The Quartz job enforces a 100-minute timeout and `[DisallowConcurrentExecution]`.

### Failure handling

[CrashReportProcessedFileEntity.cs](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportProcessedFileEntity.cs) tracks every file that did not produce a stored report, recording its state in `Status` ([CrashReportFileProcessStatus](../src/BUTR.Site.NexusMods.Domain/Enums/CrashReportFileProcessStatus.cs)):

| Status | Meaning | Retried |
| --- | --- | --- |
| `Ignored` | The file duplicates a report that another file already supplied | No |
| `Failed` | The download or parse failed, the parsing service reported a failure or returned a response the server rejected, the call dropped twice or exceeded `Parsing:CrashReportTimeout`, or the single-report write failed | Yes, with backoff |
| `UnhandledVersion` | The format version is not 12 or older, 13, or 14 | No |

#### Retry backoff

`IsRetryDue` backs off exponentially after each failed attempt (1 h, 2 h, 4 h, and so on), stopping at `MaxFailedAttempts` (8). The eighth attempt runs roughly 5 days after the first, well within the hourly job's 15-day polling window.

#### Parsing service outages vs. poison reports

The batch handler separates transient parser unavailability from individual reports that crash the parser:

- **Service unavailable**: If the parsing service is unreachable, returns 5xx, 408, or 429, or fails to recover within 2 minutes after a dropped connection, the batch aborts before writing anything. No reports are stored and no processed-file rows or retry counts are recorded. The command returns `Stopped after N reports: <reason>`, which Quartz records as the job failure, and the next hourly run resumes from the listing.
- **Poison reports**: If a report crashes the parsing service (for example, by exhausting memory), its request drops. The server waits for `/health/live` and retries that report once, running only one such retry at a time. If the connection drops a second time, the file is marked `Failed` and one attempt is counted. A poison report therefore consumes at most 8 attempts spaced by backoff while other reports continue ingesting between retries; after the eighth attempt it becomes terminal and is never sent again.

#### Database write fallback

If `WriteCrashReportsToDatabaseAsync` throws, `HandleBatchAsync` falls back to `WriteCrashReportsOneByOneAsync`, writing each parsed report in its own transaction. Any report that fails individually is recorded as `Failed` so subsequent hourly runs do not repeatedly fail the entire batch while the file remains in the listing window, and the remaining file links and processed-file rows are written afterward.

If every report in a multi-report batch fails individually, `WriteCrashReportsOneByOneAsync` throws instead of marking them all `Failed`. A total failure indicates a broader write-path problem rather than bad reports, so the retry budget of every file in the batch is preserved.

### Parsing in the parsing service

Parsing is split into two stages so code that handles untrusted report content never accesses secrets, the database, or Domain entities.

#### Stage 1: Untrusted content to plain data

This stage runs in the secret-free parsing service ([deployment.md](deployment.md#parsing-service)), or in-process in the server when `Parsing:Endpoint` is unset. Both the ingest pipeline and the analyzer endpoint share the same parsing code.

[CrashReportReader.cs](../src/BUTR.Site.NexusMods.Parsing/CrashReports/CrashReportReader.cs) rejects payloads larger than 8 MiB, replaces invalid UTF-8 sequences, removes NUL bytes and `\u0000` escapes ([CrashReportContent.cs](../src/BUTR.Site.NexusMods.Parsing/CrashReports/CrashReportContent.cs), since PostgreSQL rejects NUL in `text` and `jsonb`), and dispatches to the parser for the report version. Reports stay as raw UTF-8 bytes from download or request intake through JSON parsing; only legacy HTML is decoded to a string because the upstream HTML parser requires one, and sanitization copies bytes only when cleanup is needed. Cancellation tokens are checked between stages and per module, and a canceled parse throws rather than being recorded as a report failure.

Only the fields stored in PostgreSQL are read: id, version, metadata, exception chain, modules, and involved modules. The remaining sections (assemblies, Harmony patches, enhanced stacktrace, native modules, logs, and dumps) account for 85-98% of typical report sizes and are skipped:

- JSON reports (v13 and v14) deserialize into a minimal `StoredReport` model ([v13](../src/BUTR.Site.NexusMods.Server.CrashReport.v13/StoredReport.cs), [v14](../src/BUTR.Site.NexusMods.Server.CrashReport.v14/StoredReport.cs)) typed like each version's `CrashReportModel`, so the JSON reader skips unstored properties without materializing them.
- Legacy HTML reports are truncated before the assemblies section by [LegacyHtmlStoredParts.cs](../src/BUTR.Site.NexusMods.Server.CrashReport.v14/LegacyHtmlStoredParts.cs) whenever every stored section ends before the cut and nothing after it is needed, avoiding building an HTML document tree for the dropped tail (a Harmony patches placeholder preserves parser behavior when that list is empty). If those preconditions do not hold, the full document is parsed.

On production reports, skipping unstored sections keeps allocations under 1 MB for 3-4 MB JSON reports, and cuts 140-490 KB legacy HTML reports from 14-30 MB down to 4-8 MB. As a side effect, reports with malformed data inside unstored sections (such as an invalid type in assemblies or an unreadable Harmony patch) parse cleanly instead of failing.

Callers send `POST /parse/crash-report?version=N` with the raw UTF-8 report as the request body, avoiding JSON-string escaping and duplication of up to 8 MiB payloads. The service returns a [CrashReportParseResponse](../src/BUTR.Site.NexusMods.Parsing/Contracts/CrashReportParseResponse.cs) with one of three statuses:

- `Parsed`: the report ids, metadata, exception chain, exception text, and distinct modules (each carrying its manifest JSON as UTF-8 bytes serialized by the version's model, base64-encoded on the wire).
- `Failed`: the parse error (also returned if a report exceeds `ParsingService:CrashReportTimeout`, 1 minute).
- `UnhandledVersion`: returned for unsupported report versions.

| Version | Parser | Input |
| --- | --- | --- |
| 12 and older | `CrashReportV14.ParseLegacyHtml` | HTML, through `CrashReportParser.ParseLegacyHtml` of the parser package, after `LegacyHtmlGuard`; or, when the content is a JSON object, the crash reporter's converted JSON read with the v14 model, its exception text cleaned as in [Legacy HTML exception text](#legacy-html-exception-text) |
| 13 | `CrashReportV13.ParseJson` | JSON |
| 14 | `CrashReportV14.ParseJson` | JSON |
| Other | none | `UnhandledVersion` |

#### Stage 2: Plain data to entities

Entity mapping runs only in the server. [CrashReportParseResults.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/CrashReportParseResults.cs) treats the parsing response as untrusted input and validates it before mapping it with the tenant, file id, URL, and date.

A response is rejected, and the report is counted as a parse failure, if any of the following hold:

- The status is not a defined enum value, or `UnhandledVersion` is returned for a supported version.
- Any required list is missing.
- Counts exceed bounds: more than 64 exceptions, more than 10,000 modules, or more than 10,000 metadata entries per module.
- Any string contains NUL or exceeds what an 8 Mi-character report could produce (the exception text limit is `8 Mi + 64 x 256`).
- Any involved index is negative.
- A module manifest is not a JSON object, contains a NUL escape, is nested deeper than 64 levels, or exceeds 48 Mi characters.

After structural validation passes, Domain primitives validate module ids, versions, exception types, and the game version.

### Legacy HTML exception text

The parser package reads a legacy report's exception section as raw HTML and leaves markup in the text: the call stack's `<ol>` and `</li>`, and character entities. Older reports also write generics raw (`MbEvent<T>.InvokeList`), which the HTML parser reads as elements, so they came out lowercased with closing tags added (`MbEvent<t>.InvokeList(...)</t></t>`) and multi-argument lists turned into attributes (`Dictionary<hero, int="">`).

Two steps give legacy reports the plain-text format of JSON reports:

1. [LegacyHtmlExceptionMarkup.cs](../src/BUTR.Site.NexusMods.Server.CrashReport.v14/LegacyHtmlExceptionMarkup.cs) escapes every `<` in the exception section that does not start a `<br>`, `<ol>` or `<li>` tag before parsing, so generics stay text with their case.
2. [LegacyHtmlExceptionText.cs](../src/BUTR.Site.NexusMods.Parsing/CrashReports/LegacyHtmlExceptionText.cs) removes the list markup, closing tags and empty attribute values from each exception's type, message and call stack, then decodes entities.

Reports stored before this were cleaned once with step 2, in a one-off job since removed. Case and the original type names of multi-argument generics could not be recovered, so those reports keep lowercased generics (`MbEvent<t>`, `Dictionary<hero, int>`). The fingerprint normalisation drops generics, so the clean-up changed no fingerprint.

### File formats and the v13 and v14 projects

Format versions 13 and 14 live in separate projects: [BUTR.Site.NexusMods.Server.CrashReport.v13](../src/BUTR.Site.NexusMods.Server.CrashReport.v13/CrashReportV13.cs) pins `BUTR.CrashReport.Bannerlord.Parser` 13.0.0.82 via `VersionOverride`, and [BUTR.Site.NexusMods.Server.CrashReport.v14](../src/BUTR.Site.NexusMods.Server.CrashReport.v14/CrashReportV14.cs) pins 14.0.0.112. Despite the `Server.` prefix in their names, both projects run in the parsing service as well as the server.

Because both parser versions define identically named types under `BUTR.CrashReport.Models`, each project references its parser package with `PrivateAssets="all"` and merges it (along with HtmlAgilityPack) as internal types using ILRepack (`ILRepack.FullAuto`). Each project takes only a compile-only reference to `Parsing` for the shared contract and has no references to Domain, NodaTime, or Entity Framework Core. Both Application and the parsing service reference both projects and pass the three parse functions to `CrashReportReader` as `CrashReportParsers` (`CrashReportParser.Parsers` in Application, `ParsingReaders.CrashReportParsers` in the parsing service).

The `ExcludeAssembliesFromILRepack` target keeps shared assemblies such as `Parsing` and `Domain.Primitives` out of the merge. Keep the `System.Memory` and `System.Collections.Immutable` references as merge inputs even though they emit NU1510 warnings.

Each project defines a `System.Text.Json` source-generated `SerializerContext` for `CrashReportModel` and `ModuleModel` with case-insensitive property matching and string enums. `RelaxRequiredResolver` wraps that context and sets `IsRequired = false` on every property so reports with missing required members still parse. Because the parsers deserialize via `JsonTypeInfo` without reflection, the same code runs in the Native AOT parsing service. Aside from package version, v13 and v14 differ in only two ways: only v14 provides `ParseLegacyHtml`, and only v14 populates `OperatingSystemType` and `OperatingSystemVersion` (the v13 model lacks OS fields).

### What the server extracts

`CrashReportParseResults` maps validated parse results to a [CrashReportEntity](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportEntity.cs) (`CrashReportParityTests` verifies the mapped output against fixture snapshots):

- The crash report id, format version, and game version (`Metadata.GameVersion`).
- The exception chain from outer to inner, each stored as a `CrashReportToExceptionTypeEntity` with an `OrderIndex` and an optional `InvolvedModuleId` from `SourceModuleId`, alongside the full chain as a single text block in `Exception`.
- The metadata row: game name and version, loader name and version, launcher type and version, runtime, operating system, and a JSON document containing `BUTRLoaderVersion`, `BLSEVersion`, and `LauncherExVersion`.
- One `CrashReportToModuleEntity` per distinct module id with `OrderIndex`, `ModuleVersion`, and `InvolvedIndex` (the module's position in the report's involved list, or null).
- The mod provider for each module, parsed from the module URL as a Nexus Mods URL first and then as a Steam Workshop URL.
- A module manifest keyed by the SHA-256 hash (`ManifestHash`) of the UTF-8 module JSON bytes produced by the parser.
- One file link pointing back to the source file.

`CreatedAt` is taken from the upload date in metadata, except when the file id is exactly 8 characters long, in which case `CreatedAt` is set to the Unix epoch (the reason is not documented in the codebase). A legacy HTML or v14 report with no id receives a stable `LegacyCrashReportId` derived from the tenant and file id, whereas a v13 report keeps its uploaded id.

## Storage

All crash report tables live in the `crash_report` schema, configured in [Server.Persistence/Configurations](../src/BUTR.Site.NexusMods.Server.Persistence/Configurations/CrashReportEntityConfiguration.cs):

| Table | Entity | Content |
| --- | --- | --- |
| `crash_report.crash_report` | `CrashReportEntity` | One row per report: version, game version, exception text, URL, created date |
| `crash_report.crash_report_to_metadata` | `CrashReportToMetadataEntity` | Loader, launcher, runtime, and OS data, plus a GIN-indexed JSON column |
| `crash_report.crash_report_to_file` | `CrashReportToFileIdEntity` | Report id to crash reporter file id |
| `crash_report.crash_report_to_module` | `CrashReportToModuleEntity` | Modules of a report, with version, involved index, and mod pair |
| `crash_report.crash_report_module_manifest` | `CrashReportModuleManifestEntity` | Module manifests, keyed by hash |
| `crash_report.crash_report_to_exception_type` | `CrashReportToExceptionTypeEntity` | The exception chain, in order |
| `crash_report.crash_report_processed_file` | `CrashReportProcessedFileEntity` | Files that did not become a report, with attempts |
| `crash_report.crash_report_search` | `CrashReportSearchEntity` | One flat search row per report, with the fingerprint |
| `crash_report.crash_report_search_involved` | `CrashReportSearchInvolvedEntity` | Involved modules of a search row, by involved index |
| `crash_report.crash_report_group_search` | `CrashReportGroupSearchEntity` | One rollup row per fingerprint |
| `crash_report.crash_report_fingerprint` | `CrashReportFingerprintEntity` | Triage status of a fingerprint, per user |
| `crash_report.crash_report_saved_view` | `CrashReportSavedViewEntity` | Saved grid views, per user |
| `user.user_crash_report_feedback` | `AppUserCrashReportFeedbackEntity` | Triage status and comment of a report, per user |
| `exception.exception_type` | `ExceptionTypeEntity` | Known exception types |
| `module.module` | `ModuleEntity` | Known module ids |

`CrashReportToModuleEntity`, `CrashReportToExceptionTypeEntity`, and `CrashReportModuleManifestEntity` implement `IRequiresBuildingBlocks`, so the unit of write inserts any referenced module, exception type, and listing rows before inserting them (see [persistence.md](persistence.md)).

### The search row

[CrashReportSearchEntity.cs](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportSearchEntity.cs) backs the list endpoint. `CrashReportSearchEntity.Create` builds each row from a `CrashReportEntity`:

| Column | Source |
| --- | --- |
| `LastExceptionTypeId` | The innermost exception (highest `OrderIndex`) |
| `Fingerprint` | `CrashReportFingerprint.Compute` (see [Fingerprints](#fingerprints-and-groups)) |
| `TopInvolvedModuleId` | The involved module with the lowest involved index |
| `ModuleIds` | Every module id of the report, involved or not |
| `ModPairs` | `"{(int) ModProviderType}_{ModId}"` for each module with a mod provider |
| `InvolvedModuleIds` | Involved module ids, in involved order |
| `InvolvedModuleVersions` | Versions aligned by index with `InvolvedModuleIds`, with `""` for a module without a version |
| `InvolvedModuleVersionPairs` | `"{ModuleId}@{Version}"` for each involved module with a version |
| `FixedIn` | Null at creation. The GitHub auto-resolve sets it (see [GitHub auto-resolve](#github-auto-resolve)) |

Storing these array columns directly on the search row lets list queries filter by module with a single GIN index lookup instead of joining `crash_report_search_involved`. The table also carries B-tree indexes on `(TenantId, CreatedAt, Id)`, `(TenantId, Fingerprint)`, `(TenantId, GameVersion, CreatedAt)`, and other query paths.

[CrashReportCreatedEventHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Events/CrashReportCreatedEventHandler.cs) populates the search row. `CrashReportEntity.Create` raises `CrashReportCreatedEvent`, and the unit of write harvests it only for rows actually inserted by insert-or-ignore so replayed files do not re-trigger the event. Because the handler implements `IBeforeCommitAppEventHandler`, it runs inside the ingest transaction, inserts the search row and its involved rows, and calls `CrashReportGroupSearch.MergeAsync`.

### The group rollup: crash_report_group_search

[CrashReportGroupSearchEntity.cs](../src/BUTR.Site.NexusMods.Domain/Entities/CrashReportGroupSearchEntity.cs) stores one precomputed rollup row per tenant and fingerprint. The grouped endpoint queries this table directly instead of aggregating `crash_report_search` on every page load. Each row holds tenant-wide aggregates that do not vary by viewer:

- `Count` and `LatestCreatedAt` across all member reports.
- `LastExceptionTypeId`, which is identical for all members because the exception type feeds the fingerprint hash.
- `TopInvolvedModuleId` and `TopInvolvedModuleVersion`, taken from the group's newest report. Involved modules are not part of the fingerprint, so members can differ; `MergedWith` replaces them only when the delta is newer.
- `GameVersions`, the distinct game versions across members in natural version order (game version is not part of the fingerprint hash, so a group can span multiple game versions).
- The union arrays `ModuleIds`, `ModPairs`, `InvolvedModuleIds`, and `InvolvedModuleVersionPairs`, which drive group visibility and group module filtering.

Every writer of search rows must merge them into the rollup via [CrashReportGroupSearch.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/CrashReportGroupSearch.cs). `MergeAsync` groups new search rows by fingerprint, builds deltas with `CrashReportGroupSearchEntity.CreateDelta`, loads the current rollup row, folds in the delta with `MergedWith`, and persists it via `AddOrUpdateAsync` with an atomic database increment (`Count = db.Count + ins.Count`).

While the database-side increment prevents concurrent writers from losing a count, the array unions and latest timestamp are computed from the row read inside the transaction, so concurrent merges on the same fingerprint can drop array entries. On each merge, `MergedWith` re-sorts `GameVersions` using `NaturalStringComparer`, matching the `natural` collation used by SQL backfills.

### Reconciliation

[ReconcileCrashReportSearchCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Commands/ReconcileCrashReportSearch/ReconcileCrashReportSearchCommandHandler.cs) repairs both search tables. [CrashReportSearchReconciliationJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/CrashReportSearchReconciliationJob.cs) runs it daily at 00:00 UTC per tenant with a 6-hour timeout:

1. Finds crash reports missing a search row in batches of 1,000 and inserts their search and involved rows with insert-or-ignore (deferring rollup updates to step 6).
2. Computes the fingerprint of every search row stored without one, in batches of 500, with the same code ingest uses. The heal that follows builds those rows' groups.
3. Runs `HealGroupSearchAsync`, which reads the rollup table before aggregating `crash_report_search`. Reading the rollup first ensures that a fingerprint ingested between the two reads is rebuilt rather than mistakenly deleted as an orphan.
4. Flags a group as drifted if its rollup row is missing, if its `Count` or latest timestamp differs from `crash_report_search`, or if `CrashReportGroupSearch.WhereArraysDrifted` (run in slices of 500 fingerprints) finds that `ModuleIds`, `ModPairs`, `InvolvedModuleIds`, `InvolvedModuleVersionPairs`, or `GameVersions` is shorter than the distinct values across its members.
5. Deletes orphan rollup rows that have no remaining member rows.
6. Rebuilds each drifted group from its members using `CreateDelta` and `UpsertAsync` in chunks of 100, each in its own transaction. Failed chunks are logged while the remaining chunks continue, and the handler throws at the end if any chunk failed.

`SelectRollupInputs` omits the exception text when loading member rows so rebuilding large groups stays bounded in memory, and the rebuild automatically picks up any rows created in step 1. Drift typically arises when a replayed event over-counts a group by one or when concurrent merges on the same fingerprint drop array entries.

## Fingerprints and groups

### How the code computes a fingerprint

[CrashReportFingerprint.cs](../src/BUTR.Site.NexusMods.Domain/Helpers/CrashReportFingerprint.cs) joins these inputs with `\n`:

1. The innermost exception type (`LastExceptionTypeId`).
2. The first five frames of the innermost exception, each reduced to its bare method name.
3. Only when those frames include a patching library frame (`HarmonyLib.`, `MonoMod.`) and are otherwise only runtime frames (`System.`, `Microsoft.`): the first frame of the enclosing exceptions, innermost first, that is neither. A failed Harmony patch then names the mod that applied it. Only one frame is added, so the key does not depend on how deep the outer stack was captured.

A report with no frames at all is keyed by its type and `report:` plus the public report id, the last path segment of its URL. It forms a group of its own instead of merging with every frameless report of the same type.

The innermost exception is the text after the last `Inner Exception information` marker, or the whole text when there is none. Its frames are the trimmed lines that start with `at` followed by a space. Each frame:

- keeps the text before the first `(`, which drops parameters, legacy `</li>` and the ` in <path>:line N` suffix;
- is HTML-decoded, since legacy reports can store `&lt;` and `&gt;`;
- drops generic arguments (`<...>` after a name), which also removes legacy HTML tags;
- keeps a compiler-generated segment (`<...>` at the start of a name) lowercased, with its kind letter but not its ordinal: `<OnTick>b__12_0` becomes `<ontick>b`, `<>c__DisplayClass3_0` becomes `<>c` and the nested `<<LoadAsync>b__0>d` becomes `<<loadasync>b>d`. The ordinal changes between builds; lowercasing matches the legacy HTML parser;
- drops a trailing Harmony `_PatchN` suffix and keeps the last space-separated token, which drops the return type.

`at void Ns.Type<T>.Method_Patch1(Arg a) in file.cs:line 5` becomes `Ns.Type.Method`.

The UTF-8 bytes are hashed with `XxHash64` and encoded with `CrockfordBase32`. Involved modules, their versions and the game version are not part of the key, so a crash keeps its group across mod and game updates and across report formats. Overloads of one method share a key. The findings behind this key are in [crash-fingerprint.md](crash-fingerprint.md).

The key is computed from the stored exception text and URL, so every search row can be recomputed without the raw report. The `RecomputeCrashReportFingerprints` and `ResetCrashReportFingerprints` migrations switched to this key by blanking every fingerprint, the rollup and the group statuses; the reconciliation job then fills the fingerprints and rebuilds the groups. While any row is still blank, ingest raises no `crash_report.fingerprint.new` event, since a known crash would look new. Old group statuses and `fixes fp:` references were not carried over.

### What a group is

A group is the set of search rows sharing a tenant and fingerprint. `crash_report_group_search` stores its precomputed summary, and the grouped grid displays one row per group.

### Triage state

Triage state is stored per user, so one user's status does not affect what another user sees:

| Level | Table | Enum | Written by |
| --- | --- | --- | --- |
| One report | `user.user_crash_report_feedback` | `CrashReportStatus`: New, BeingLookedAt, NotMyFault, Known, Duplicate, CannotReproduce, Fixed | `UpdateCrashReportCommand` |
| One group | `crash_report.crash_report_fingerprint` | `CrashReportFingerprintStatus`: Unresolved, NotMyFault, Known, Duplicate, CannotReproduce, Fixed | `ResolveCrashReportGroupCommand`, GitHub auto-resolve |

Both tables also store a comment. `CrashReportFingerprintEntity` uses a composite primary key of tenant, fingerprint, and user id.

### How a group gets resolved

Shared resolution logic lives in [CrashReportGroupResolution.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/CrashReportGroupResolution.cs). `ResolveForUserAsync` runs five steps:

1. Returns false if the fingerprint is empty.
2. When `applyVisibilityCheck` is set, calls `CanSeeGroupAsync` to verify that the user can see at least one search row for the fingerprint.
3. When `skipIfUpdatedSince` is set, skips the write if the user's fingerprint row has an `UpdatedAt` at or after that timestamp.
4. Upserts `CrashReportFingerprintEntity` with the status, comment, and timestamp.
5. When `fixedIn` is provided, sets `FixedIn` on every search row of the fingerprint where `FixedIn` is still null (first value wins).

[ResolveCrashReportGroupCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Commands/ResolveCrashReportGroup/ResolveCrashReportGroupCommandHandler.cs) invokes this for the current user, skipping the visibility check for staff and normalizing a null status to `Unresolved` and a null comment to an empty string.

### GitHub auto-resolve

A merged GitHub pull request can automatically resolve one or more groups when its title or body contains a closing keyword followed by a fingerprint reference, such as `fixes fp:3QK7M2ZB1D0XA`. [CrashReportFingerprintReferenceParser.cs](../src/BUTR.Site.NexusMods.Application/GitHub/CrashReportFingerprintReferenceParser.cs) matches references with a case-insensitive regex, uppercases each match, and removes duplicates:

```text
(?:fix(?:e[sd])?|close[sd]?|resolve[sd]?)\s+fp:([0-9A-HJKMNP-TV-Z]{6,20})
```

Three entry points feed the shared processor in [GitHubMergedPullRequestProcessor.cs](../src/BUTR.Site.NexusMods.Application/GitHub/Services/GitHubMergedPullRequestProcessor.cs):

| Entry point | Trigger | Code |
| --- | --- | --- |
| Webhook | GitHub sends a `pull_request` delivery | [GitHubWebhookController.cs](../src/BUTR.Site.NexusMods.Server/Controllers/GitHubWebhookController.cs), `ReceiveGitHubMergedPullRequestWebhookCommand` |
| Startup sweep | Server start | `GitHubWebhookEventSweepJob`, `SweepGitHubWebhookEventsCommand` |
| Reconciliation | Every day at 02:00 UTC, global | [GitHubMergedPullRequestReconciliationJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/GitHubMergedPullRequestReconciliationJob.cs), `ReconcileGitHubMergedPullRequestsCommand` |

The webhook endpoint handles deliveries as follows:

1. `POST /api/v1/github/webhook` returns 404 when `GitHubOptions.WebhookSecret` is empty, disabling the feature.
2. The controller verifies the `X-Hub-Signature-256` HMAC of the raw body with `GitHubWebhookSignature`, returning 401 on mismatch.
3. Non-`pull_request` events, malformed payloads, and pull requests that are not closed and merged return 200 so GitHub does not resend them.
4. `X-GitHub-Delivery` must be a non-empty GUID and keys the inbox row.
5. Because GitHub does not retry deliveries, `ReceiveGitHubMergedPullRequestWebhookCommandHandler` persists a `GitHubWebhookEventEntity` in `github.webhook_event` before calling the processor, skipping any delivery already marked `Processed`.
6. After running the processor, the handler marks the row `Processed` or `Failed` and increments `Attempts`.

At server startup, `GitHubWebhookEventSweepJob` processes up to 500 webhook rows that are not `Processed` and have fewer than `MaxAttempts` (5) attempts.

To catch missed deliveries, the daily reconciliation job iterates over each distinct GitHub repository in `IntegrationLinkedListingEntity`, fetches (and refreshes if expired) an access token from one of the linked owners, looks up the repository by numeric id, fetches the 100 most recently updated closed pull requests, and processes those merged within the last 48 hours.

`GitHubMergedPullRequestProcessor` performs the resolution:

1. Parses fingerprint references from the pull request title and body, stopping early if none are found.
2. Looks up `IntegrationLinkedListingEntity` rows with `ModProviderType.GitHubRepository` matching the numeric repository id (unlinked repositories resolve nothing).
3. Updates `Name` on the matching `ModListingEntity` rows to the `owner/repo` full name.
4. For each link created on or before the merge time, finds the referenced fingerprints visible to that user in that tenant.
5. For each visible fingerprint, calls `ResolveForUserAsync` with status `Fixed`, comment `Fixed by owner/repo#N`, `fixedIn = owner/repo#N`, and `skipIfUpdatedSince = mergedAt` so any status the user manually set after the merge is preserved.

The frontend peek panel renders `FixedIn` as a link to the GitHub pull request.

## Crash report endpoints and queries

### Endpoints

[CrashReportsController.cs](../src/BUTR.Site.NexusMods.Server/Controllers/CrashReportsController.cs) requires `[AppAuthorization]` and `[TenantRequired]`, accepting either a browser session or an API key along with a tenant. Routes use kebab case:

| Method and route | Handler | Purpose |
| --- | --- | --- |
| `GET /api/v1/crash-reports/paginated` | `GetCrashReportsPaginatedQuery` | One page of reports |
| `GET /api/v1/crash-reports/grouped` | `GetCrashReportsGroupedQuery` | One page of fingerprint groups |
| `GET /api/v1/crash-reports/stats` | `GetCrashReportStatsQuery` | Counters for the screen header |
| `PATCH /api/v1/crash-reports` | `UpdateCrashReportCommand` | Set the caller's status and comment on one report |
| `PATCH /api/v1/crash-reports/group-resolve` | `ResolveCrashReportGroupCommand` | Set the caller's status and comment on one group |
| `GET /api/v1/crash-reports/Views` | `GetCrashReportViewsQuery` | The caller's saved views |
| `POST /api/v1/crash-reports/Views` | `SaveCrashReportViewCommand` | Create a view, or update it when `ViewId` is set |
| `DELETE /api/v1/crash-reports/Views/{viewId}` | `DeleteCrashReportViewCommand` | Delete one of the caller's views |

Other controllers exposing crash report data:

- [ReportsController.cs](../src/BUTR.Site.NexusMods.Server/Controllers/ReportsController.cs) serves `GET /api/v1/reports/{id}.html` anonymously through `GetCrashReportQuery`, fetching HTML from the crash reporter for ASCII alphanumeric file ids. Because browser links cannot send the `Tenant` header, public tenants can be passed via the `tenant` query parameter; requesting a non-public tenant in the query returns 403.
- [CrashReportsAnalyzerController.cs](../src/BUTR.Site.NexusMods.Server/Controllers/CrashReportsAnalyzerController.cs) serves `POST /api/v1/crash-reports-analyzer/diagnostics?version=N` anonymously, accepting a raw report body up to 8 MiB (`RequestSizeLimit`, returning 413 above that limit). A legacy route without the `version` query parameter remains active for released clients, reading the version from the JSON body and serializing enums in camel case. Requests are rate-limited under `crash-report-diagnostics` to 20 calls per minute per client IP (fixed window, returning 429 when exceeded). Unparseable reports return 400. If the parsing service is unavailable, saturated (both analyzer slots busy), crashes on the request, or exceeds `Parsing:DiagnosticsTimeout` (30 s), both routes return a 503 Problem Details response immediately with `Retry-After: 30` without waiting or retrying.
- [CrashTriageTools.cs](../src/BUTR.Site.NexusMods.Server/Mcp/CrashTriageTools.cs) exposes MCP tools for automated triage: `list_fingerprints` and `get_fingerprint_summary` call the grouped query, `get_fingerprint_breakdown` calls `GetFingerprintBreakdownQuery` (per-group aggregates over all of a group's search rows; see [server-api.md](server-api.md#mcp-endpoint)), `search_crash_reports` calls the paginated query, `find_mods_for_module` calls `GetModsForModuleQuery`, and `resolve_fingerprint` sends `ResolveCrashReportGroupCommand`.

There is no CSV export for crash reports; although the server registers CSV output formatters for types implementing `ICsvFile`, no server type implements that interface.

### Visibility

[UserModAccess.cs](../src/BUTR.Site.NexusMods.Application/Shared/UserModAccess.cs) builds visibility predicates. Staff (`ApplicationRole.IsStaff`: Moderator, Administrator, and SuperAdministrator) see all reports in the tenant.

Non-staff users see a report when any of the following is true:

- `ModuleIds` contains a module the user can access (modules linked directly via `AppUserLinkedModuleEntity`, or modules linked to the user's listings). Because `ModuleIds` includes every loaded module, a present but uninvolved module also grants visibility.
- `ModPairs` contains the mod pair of one of the user's listings (listings owned via an integration link or grouped under a mod the user linked).
- The user has a feedback row on the report.

For grouped views, `LoadCrashReportGroupVisibilityFilterAsync` checks the same union arrays on the rollup row, so a group is visible whenever at least one member report is visible. Feedback-based access is translated to fingerprint access by looking up fingerprints of reports the user has commented on or triaged. Visible groups always display their full tenant-wide count and latest timestamp.

`UpdateCrashReportCommand` enforces the same visibility filter and returns not found for invisible reports. `LoadCrashReportVisibilityAsync` passes feedback report ids as a parameter list rather than an `EXISTS` subquery because the subquery prevents PostgreSQL from choosing parallel plans and slows paging counts.

### The list endpoint

[GetCrashReportsPaginatedQueryHandler.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Queries/GetCrashReportsPaginated/GetCrashReportsPaginatedQueryHandler.cs) queries `crash_report_search` with LEFT JOINs to the caller's feedback rows, the caller's fingerprint rows, and metadata rows (for `Runtime`). Using LEFT JOINs rather than correlated subqueries avoids PostgreSQL re-evaluating a correlated subquery for every visible row when sorting by a joined field; because each join matches a full entity key, rows are never duplicated.

Results project to [UserCrashReportModel](../src/BUTR.Site.NexusMods.Application/CrashReport/Models/UserCrashReportModel.cs), defaulting `Status` to `New` and `FingerprintStatus` to `Unresolved` when the caller has no row. After materialization, `Hydrate` rebuilds `ModuleIdToVersion` from the aligned arrays and strips empty strings from `ModuleVersions`.

### Filter terms

[CrashReportModuleFilter.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Queries/GetCrashReportsPaginated/CrashReportModuleFilter.cs) extracts module filter terms from the `Filters` string before the generic Sieve filter runs. It splits on unescaped commas and accepts `@=*`, `@=`, and `==` as array containment operators:

| Name | List endpoint matches | Grouped endpoint matches |
| --- | --- | --- |
| `Module` (canonical) | `id`: `InvolvedModuleIds`. `id@version`: `InvolvedModuleVersionPairs` | The same arrays on the rollup |
| `InvolvedModuleIds` | `InvolvedModuleIds` | `InvolvedModuleIds` |
| `ModuleIds` | `ModuleIds` (all modules) | `ModuleIds` |
| `ModuleVersionPairs` | `InvolvedModuleVersionPairs` | `InvolvedModuleVersionPairs` |
| `ModuleVersions` | `InvolvedModuleVersions` | Not handled |
| `ModPairs` | `ModPairs` | `ModPairs` |
| `GameVersion` | Not handled here, the general filter compares the scalar | `GameVersions` contains the value |

`Module` is the unified module filter (`Module@=Bannerlord.Harmony` or `Module@=Bannerlord.Harmony@v1.0.0`). Values split at the last `@`, and pairs with an empty side are dropped as malformed. The remaining field names act as aliases for saved views and external callers. Field order in `HandledFields` matters: longer prefixes must appear first so `ModuleIds@=x` is not parsed as `Module` with value `Ids@=x`.

The list endpoint also takes `ReportId==A14940`, the report's public id or its full URL, compared without case. [CrashReportIdFilter.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Queries/GetCrashReportsPaginated/CrashReportIdFilter.cs) extracts it before the general filter and resolves it through the `(tenant, file_id)` index of `crash_report_to_file`, where public ids are stored uppercase; a suffix match on the URL would scan every row. Only `==` is supported, once per request.

All other filter terms are evaluated by the general filter against the projected model (see [server-api.md](server-api.md)). The frontend sends `GameVersion==`, `ExceptionType==`, `Fingerprint==`, `FingerprintStatus==`, `Status==`, `CreatedAt>=`, `CreatedAt<=`, and `Exception@=*` (free-text search) to the list endpoint, and `Latest`, `Status`, `ExceptionType`, and `Fingerprint` to the grouped endpoint.

### Sort order and page queries

Sorts reference model property names, prefixed with `-` for descending order. The list endpoint defaults to `CreatedAt` with `Id` as tiebreaker; the grouped endpoint defaults to `Latest` with `Fingerprint` as tiebreaker. [PagingQueryableExtensions.cs](../src/BUTR.Site.NexusMods.Querying/PagingQueryableExtensions.cs) clamps page size to 5 through 500.

The list endpoint uses `PagingDeferredAsync`, running a `COUNT` followed by a deferred-join page query:

```sql
SELECT ... WHERE id IN (SELECT id ... ORDER BY <sort> LIMIT n OFFSET m)
```

Because `crash_report_search` rows are wide (exception text and arrays) and computed sort keys (`Status`, `FingerprintStatus`, `Runtime`) are unindexed, the inner query sorts only the key and sort expression (with EF Core pruning unused columns), and the outer query fetches full rows only for the page. `DeferredPage` embeds the inner query as an expression tree rather than a constant `IQueryable` so EF Core translates it in SQL instead of falling back to a hidden synchronous client-side query.

The grouped endpoint uses `PagingWithWindowTotalAsync`, projecting `Total = PostgresWindowFunctions.CountOverAll()` (`count(*) OVER ()`) so a non-empty page completes in a single round trip. An empty first page indicates zero rows, while an empty later page runs a fallback `COUNT` for the total.

Window totals stay accurate only when every filter executes at the same query level as the window function. [CrashReportGroupRow.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Queries/GetCrashReportsGrouped/CrashReportGroupRow.cs) mirrors the property names of `CrashReportGroupModel` so filter resolution targets the projected row directly, and `WindowTotalTranslationTests` verifies that every filter the frontend sends keeps the window function in the outer `SELECT`.

## Commands, queries, and event handlers

All handlers live under [Application/CrashReport](../src/BUTR.Site.NexusMods.Application/CrashReport).

### Commands

| Command | Purpose | Called by |
| --- | --- | --- |
| `ProcessCrashReportsCommand` | Ingest reports of the last 15 days | `CrashReportProcessorJob` (hourly) |
| `ProcessAllCrashReportsCommand` | Ingest every file the crash reporter holds | `CrashReportAllProcessorJob` (not registered in `Program.cs`) |
| `ReconcileCrashReportSearchCommand` | Create missing search rows and heal the group rollup | `CrashReportSearchReconciliationJob` (daily) |
| `ResolveCrashReportGroupCommand` | Set the caller's status on a fingerprint | `CrashReportsController.GroupResolve`, MCP `resolve_fingerprint` |
| `UpdateCrashReportCommand` | Set the caller's status and comment on a report | `CrashReportsController.UpdateAsync` |
| `SaveCrashReportViewCommand` | Create or update a saved view | `CrashReportsController.SaveView` |
| `DeleteCrashReportViewCommand` | Delete a saved view | `CrashReportsController.DeleteView` |

`SaveCrashReportViewCommandValidator` validates the view name and restricts the payload to a JSON object of at most 64 KiB.

### Queries

| Query | Purpose | Called by |
| --- | --- | --- |
| `GetCrashReportsPaginatedQuery` | Page of visible reports | `CrashReportsController.Paginated`, MCP `search_crash_reports` |
| `GetCrashReportsGroupedQuery` | Page of visible groups | `CrashReportsController.Grouped`, MCP `list_fingerprints` and `get_fingerprint_summary` |
| `GetCrashReportStatsQuery` | `NewThisWeek`, `AwaitingTriage`, and `Fixed30d` over the visible reports | `CrashReportsController.Stats` |
| `GetCrashReportViewsQuery` | The caller's saved views, oldest first | `CrashReportsController.Views` |
| `GetCrashReportQuery` | The HTML of one report from the crash reporter | `ReportsController.GetAllAsync` |
| `GetCrashReportDiagnosticsQuery` | Parse a submitted report through the parsing service (diagnostics slots) and return module suggestions | `CrashReportsAnalyzerController` |

`GetCrashReportStatsQuery` computes per-user counters: a report counts as awaiting triage when the caller has neither a non-`New` report status nor a non-`Unresolved` fingerprint status, and counts as fixed when the caller marked either the report or its fingerprint `Fixed` and `CreatedAt` falls within the last 30 days.

`GetCrashReportDiagnosticsQuery` resolves a keyed `ICrashReportDiagnosticService` per tenant. Only Bannerlord registers one ([BannerlordCrashReportDiagnosticService.cs](../src/BUTR.Site.NexusMods.Application/CrashReport/Services/BannerlordCrashReportDiagnosticService.cs)), while other tenants return an empty result. The Bannerlord service suggests updating any module named by a `TypeLoadException`, `MissingFieldException`, `MissingMemberException`, or `MissingMethodException`.

### Event handlers

Both handlers subscribe to `CrashReportCreatedEvent` and run before the ingest transaction commits (see [eventing-and-jobs.md](eventing-and-jobs.md) for event pipeline mechanics):

| Handler | Work |
| --- | --- |
| `CrashReportCreatedEventHandler` | Inserts the search row and its involved rows, and merges the group rollup |
| `CrashReportEventLogEventHandler` | Writes event log rows, webhook deliveries, and owner notifications |

`CrashReportEventLogEventHandler` always records a `crash_report.created` event and flushes the transaction before checking whether any other search row shares the fingerprint, ensuring that only the first report of a new fingerprint in a batch emits `crash_report.fingerprint.new`. It creates webhook deliveries for enabled subscriptions belonging to the report's owners (resolved via `UserModAccess.UsersSeeingModules` over the involved modules and their mod pairs) and all users with a staff role grant, and queues `NewCrashReport` notifications (plus `NewCrashReportFingerprint` when the fingerprint is new) for owners.

## Statistics

Statistics tables live in the `statistics` schema, populated by Quartz jobs and served by [StatisticsController.cs](../src/BUTR.Site.NexusMods.Server/Controllers/StatisticsController.cs) under `[AppAuthorization, TenantRequired]`. Unlike crash report list queries, statistics endpoints apply no per-user visibility filter and return tenant-wide data:

| Statistic | Table | Filled by | Schedule | Endpoint |
| --- | --- | --- | --- | --- |
| Crash reports per day | `statistics.crash_report_per_day` | `UpdateCrashReportsPerDayCommand` | Daily, 00:00 UTC | `GET /api/v1/statistics/crash-reports-per-day` |
| Crash reports per month | `statistics.crash_report_per_month` | `UpdateCrashReportsPerMonthCommand` | First day of month, 00:00 UTC | `GET /api/v1/statistics/crash-reports-per-month` |
| Involved module scores | `statistics.crash_score_involved` | `UpdateInvolvedModulesCommand` | Hourly | `GET /api/v1/statistics/involved-modules` |
| Top exception types | `statistics.top_exceptions_type` | `UpdateTopExceptionsTypesCommand` | Hourly | `GET /api/v1/statistics/top-exceptions-types` |
| Top exceptions | `statistics.top_exceptions_type`, or live | `GetTopExceptionsQuery` | On demand | `GET /api/v1/statistics/top-exceptions` |

### Per day and per month

[CrashReportModuleAggregation.cs](../src/BUTR.Site.NexusMods.Application/Statistics/Commands/CrashReportModuleAggregation.cs) counts involved modules for reports created in a time range, grouping by game version, mod provider type, mod id, module id, and module version (assigning `ModProviderType.None` and `ModProviderModId.None` when no provider is present). Each command replaces all rows for its day or month with `ReplaceAllAsync`.

[CrashReportsPerDayAnalyzerJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/CrashReportsPerDayAnalyzerJob.cs) resumes from the latest stored day (recomputing it in case additional reports arrived after the previous run) and executes one command per day up to today, starting at 2022-07-05 when the table is empty. It stops on the first failed day so the resume point does not advance past a gap. [CrashReportsPerMonthAnalyzerJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/CrashReportsPerMonthAnalyzerJob.cs) follows the same pattern per month starting at 2022-07-01.

`GetCrashReportsPerDayQuery` and `GetCrashReportsPerMonthQuery` are both served by [BaseGetCrashReportsPerDateQueryHandler.cs](../src/BUTR.Site.NexusMods.Application/Statistics/Queries/BaseGetCrashReportsPerDateQueryHandler.cs) and accept `From`, `To`, `ModProviderType`, and optional arrays `ModIds`, `GameVersions`, `ModuleIds`, and `ModuleVersions`.

### Involved module scores

[UpdateInvolvedModulesCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/Statistics/Commands/UpdateInvolvedModules/UpdateInvolvedModulesCommandHandler.cs), triggered hourly by `CrashReportAnalyzerProcessorJob`, groups every `crash_report_to_module` row by game version, module id, and module version, counts rows with and without an involved index, stores `Score = involved / total` and `RawValue = involved`, and replaces the full table.

[GetInvolvedModulesQueryHandler.cs](../src/BUTR.Site.NexusMods.Application/Statistics/Queries/GetInvolvedModules/GetInvolvedModulesQueryHandler.cs) returns `1 - Score` alongside `CountStable` (not involved) and `CountUnstable` (involved), nested by game version, module, and version, with optional `GameVersions`, `ModuleIds`, and `ModuleVersions` filters.

### Top exception types

[UpdateTopExceptionsTypesCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/Statistics/Commands/UpdateTopExceptionsTypes/UpdateTopExceptionsTypesCommandHandler.cs), triggered hourly by `TopExceptionsTypesAnalyzerProcessorJob`, counts reports by their innermost exception type and replaces the full table.

`GetTopExceptionTypesQuery` returns each type with its percentage of the total. `GetTopExceptionsQuery` returns counts and percentages: when `Days` is specified it aggregates live over that window; otherwise it reads the precomputed table and falls back to a live query over all reports if the table is empty.

## Autocomplete

Autocomplete suggestions are stored in `autocomplete.autocomplete`, keyed by tenant, `Type`, and `Value`. `AutocompleteService.GenerateName` formats standard keys as `"{EntityName}.{PropertyName}"` from a property expression, while composite keys live in [AutocompleteKeys.cs](../src/BUTR.Site.NexusMods.Application/Autocomplete/Services/AutocompleteKeys.cs).

### Sources

| Key | Built from | Endpoint |
| --- | --- | --- |
| `CrashReportEntity.GameVersion` | Game version of every report | `GET /api/v1/autocomplete/game-versions` |
| `CrashReportToModuleEntity.ModuleId` | Every module id in a report | `GET /api/v1/autocomplete/module-ids` |
| `CrashReportToModuleEntity.ModuleVersion` | Every module version in a report | `GET /api/v1/autocomplete/module-versions` without `moduleId` |
| `CrashReportToModuleEntity.ModuleIdVersionPair` | `CrashReportSearchEntity.InvolvedModuleVersionPairs` | `GET /api/v1/autocomplete/module-versions` with `moduleId` |
| `CrashReportToExceptionTypeEntity.ExceptionTypeId` | Every exception type in a report | `GET /api/v1/autocomplete/exception-types` |
| `ModLinkedModuleEntity.ModuleId` | Modules linked to mods | `GET /api/v1/autocomplete/module-ids-mods` |

`GET /api/v1/autocomplete/mod-names` bypasses the autocomplete table: [GetModNamesQueryHandler.cs](../src/BUTR.Site.NexusMods.Application/Autocomplete/Queries/GetModNames/GetModNamesQueryHandler.cs) queries `ModListingEntity.Name` directly and returns up to 10 names, each with its provider and `"{providerType}_{modId}"` pair for the `ModPairs` filter.

`ModuleIdVersionPair` is deliberately sourced from `CrashReportSearchEntity.InvolvedModuleVersionPairs` because that is the exact column matched by the `Module` filter, guaranteeing that every suggestion covers involved modules and returns at least one report.

### How the job fills the table

[AutocompleteProcessorProcessorJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/AutocompleteProcessorProcessorJob.cs) runs hourly per tenant and dispatches six commands sequentially. A failure in one command does not block the remaining commands, and all failures are reported at the end:

| Command | Service call |
| --- | --- |
| `UpdateCrashReportGameVersionsCommand` | `RebuildAsync(CrashReportEntity.GameVersion)` |
| `UpdateCrashReportModuleIdsCommand` | `RebuildAsync(CrashReportToModuleEntity.ModuleId)` |
| `UpdateCrashReportModuleVersionsCommand` | `RebuildAsync(CrashReportToModuleEntity.ModuleVersion)` |
| `UpdateCrashReportModuleIdVersionPairsCommand` | `RebuildByKeyAsync(ModuleIdVersionPair, CrashReportSearchEntity.InvolvedModuleVersionPairs)` |
| `UpdateCrashReportExceptionTypesCommand` | `RebuildAsync(CrashReportToExceptionTypeEntity.ExceptionTypeId)` |
| `UpdateLinkedModuleIdsModsCommand` | `RebuildAsync(ModLinkedModuleEntity.ModuleId)` |

[AutocompleteService.cs](../src/BUTR.Site.NexusMods.Application/Autocomplete/Services/AutocompleteService.cs) queries distinct values in PostgreSQL (translating `SelectMany` on array columns into an `unnest` join) and replaces all rows for each key with `ReplaceAllAsync`.

### Lookup

`AutocompleteByKeyAsync` trims and lowercases the query string, returning empty results for inputs shorter than 2 characters. Otherwise it performs a case-insensitive substring match and returns up to 10 sorted values.

When called with a `moduleId`, `GetModuleVersionsQueryHandler` searches the pair set for `"{moduleId}@{input}"`, retrieves up to 25 matches, and filters them to pairs starting with `"{moduleId}@"` (removing false positives where another module id ends with the requested id). Without `moduleId`, suggestions span every module, so a chosen version may match no reports for a particular module.

## Frontend

[CrashReportsScreen.tsx](../src/frontend/src/features/crashReports/CrashReportsScreen.tsx) implements the crash report grid, mounted at [routes/_app/crash-reports.tsx](../src/frontend/src/routes/_app/crash-reports.tsx). Filters live in URL search parameters (`module`, `game`, `exceptionType`, `fp`, `mod`, `modn`, `q`, and the legacy `mv`) so other screens can link directly to filtered views, and [routes/crash-reports-viewer.tsx](../src/frontend/src/routes/crash-reports-viewer.tsx) redirects the legacy Blazor viewer URL to `/crash-reports`.

[api.ts](../src/frontend/src/features/crashReports/api.ts) calls these endpoints through the generated client:

- `GET /api/v1/crash-reports/paginated` and `GET /api/v1/crash-reports/grouped`, with filter strings built by `buildCrashSieve` and `buildGroupedSieve`.
- `GET /api/v1/crash-reports/stats`.
- `PATCH /api/v1/crash-reports` and `PATCH /api/v1/crash-reports/group-resolve` for triage updates.
- `GET`, `POST`, and `DELETE` on `/api/v1/crash-reports/Views`.
- Autocomplete endpoints for `module-ids`, `module-versions`, `mod-names`, `exception-types`, and `game-versions`.

Each grid row links to the report `url` on the crash reporter. See [frontend.md](frontend.md) for the rest of the frontend application.
