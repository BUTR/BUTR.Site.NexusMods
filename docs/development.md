# Development guide

This repository contains an ASP.NET Core server under `src/` and a React frontend under [src/frontend](../src/frontend), backed by PostgreSQL. Building the server generates the OpenAPI specification at [src/BUTR.Site.NexusMods.Server.json](../src/BUTR.Site.NexusMods.Server.json), which the frontend uses to generate its typed API client.

For system layers and request flow, see [architecture.md](architecture.md). For a project-by-project inventory, see [PROJECTS.md](PROJECTS.md).

## Contents

- [Prerequisites](#prerequisites)
- [First run](#first-run)
- [Build system](#build-system)
- [Database and EF Core](#database-and-ef-core)
- [Tests](#tests)
- [Live-test stack](#live-test-stack)
- [Code style and checks](#code-style-and-checks)
- [CI and delivery](#ci-and-delivery)
- [Common tasks](#common-tasks)

## Prerequisites

| Tool | Version | Notes |
| --- | --- | --- |
| .NET SDK | 11.0 (band 11.0.100) | The [Dockerfile](../src/BUTR.Site.NexusMods.Server/Dockerfile) build stage uses `sdk:11.0.100`, and [dotnet-format.yml](../.github/workflows/dotnet-format.yml) installs `11.0.x`. |
| ASP.NET Core runtime | 10.0 | Most projects target `net10.0`. The final container image uses `aspnet:10.0.15-noble-chiseled`. |
| `wasm-tools` workload | SDK band 11.0.100 | Required only for [BUTR.Site.NexusMods.WasmTools](../src/BUTR.Site.NexusMods.WasmTools), whose [global.json](../src/BUTR.Site.NexusMods.WasmTools/global.json) pins SDK `11.0.100` with `rollForward: latestMinor`. |
| `dotnet-ef` | Any version matching EF Core 10 | Install as a global tool; the repository has no local tool manifest. |
| Node.js | 24 | [frontend.yml](../.github/workflows/frontend.yml) runs on Node 24. pnpm 11 requires Node 22.13 or later. |
| pnpm | 11.29.0 | Declared in the `packageManager` field of [package.json](../src/frontend/package.json). |
| PostgreSQL | 17 (used in the live-test stack) | The live-test stack runs `postgres:17-alpine`. The EF model defines an ICU collation named `natural`, so PostgreSQL must be built with ICU support. |
| Podman or Docker, Python 3.9+, bash | Any | Required only for the [live-test stack](#live-test-stack). On Windows, run the scripts under Git Bash. |

The repository root has no `global.json`; only the WasmTools project defines one.

## First run

### Configure the server

> **Warning:** Do not point a local server at a shared or production database. The server applies pending EF Core migrations automatically on startup, so an accidental connection (such as a maintainer's `appsettings.Development.json` pointing to a remote database with real credentials) will migrate that database.

1. Copy [appsettings.Development.example.json](../src/BUTR.Site.NexusMods.Server/appsettings.Development.example.json) to `appsettings.Development.json` in the same directory (Git ignores the local copy).
2. Point both `ConnectionStrings:Main` and `ConnectionStrings:Replica` to a local PostgreSQL database. The example file only defines `Main`, but [ConnectionStringsOptions.cs](../src/BUTR.Site.NexusMods.Server/Options/ConnectionStringsOptions.cs) validates that both are present.
3. Add `NexusModsUsers` and `GitHub` sections. Both are omitted from the example file, yet their validators require `ClientId` and `RedirectUri` (plus `ClientSecret` for GitHub).
4. Fill in the remaining configuration sections: `NexusMods`, `SteamAPI`, `SteamDepot`, `CrashReporter`, `Discord`, `Email`, `Oltp`, `Cors`, and `ForwardedHeaders`.

The server validates every options section before connecting to the database and exits with code 1 if any required value is missing. See [deployment.md](deployment.md#required-settings) for the full list of required keys, and [configuration.md](configuration.md) for `Oltp`, `Cors`, and `ForwardedHeaders`.

By default, the example settings bind Kestrel to `http://*:5000` and set `Email:SiteBaseUrl` to `http://localhost:5173` (the Vite dev server port).

### Start the server

The default profile in [launchSettings.json](../src/BUTR.Site.NexusMods.Server/Properties/launchSettings.json) sets `ASPNETCORE_ENVIRONMENT` to `Development`.

```bash
dotnet run --project src/BUTR.Site.NexusMods.Server
```

On startup, [Program.cs](../src/BUTR.Site.NexusMods.Server/Program.cs) runs three steps in order:

1. Validates all options sections.
2. Calls `SeedDbContextAsync<BaseAppDbContext>()` (defined in [HostExtensions.cs](../src/BUTR.Site.NexusMods.Server/Extensions/HostExtensions.cs)), which runs `Database.MigrateAsync()` to apply pending migrations.
3. Starts the host, the Quartz scheduler, and the HTTP endpoints.

Local environments and Debug builds alter a few defaults:

- In `Development`, the server enables the developer exception page.
- In `Development` with an empty `Cors:AllowedOrigins`, CORS allows any origin. Outside `Development`, an empty list disables CORS.
- In `Debug` builds, scheduled and startup Quartz triggers are parked at `DateTimeOffset.MaxValue` so background jobs do not fire automatically. Trigger jobs manually through the Quartz admin endpoint (see [Add a Quartz job](#add-a-quartz-job)).
- In `Debug` builds, EF Core sensitive data logging is enabled.

Health checks are mapped at `/health/live` and `/health/ready`, with `/health/ready` including the database check.

### Start the frontend

1. Move into the frontend directory:

   ```bash
   cd src/frontend
   ```

2. Install dependencies:

   ```bash
   pnpm install
   ```

3. Generate the typed API client (`src/api/generated` is not tracked in Git, so a fresh clone will not have it):

   ```bash
   pnpm api:generate
   ```

4. To target your local backend instead of `https://sitenexusmods3.butr.link/`, set `VITE_BACKEND_ENDPOINT` in `.env.local` (for example, `http://localhost:5000/`).
5. Start the Vite dev server on `http://localhost:5173`:

   ```bash
   pnpm dev
   ```

The frontend also supports a standalone demo mode that runs without a backend; see [frontend.md](frontend.md) for details.

## Build system

### Build files

| File | Purpose |
| --- | --- |
| [src/BUTR.Site.NexusMods.sln](../src/BUTR.Site.NexusMods.sln) | Main solution containing the server, libraries, source generators, and test project (excludes WasmTools). Solution folders also reference workflows and build files. |
| [src/Directory.Build.props](../src/Directory.Build.props), [src/Directory.Build.targets](../src/Directory.Build.targets) | Import every `*.props` and `*.targets` file from [build/](../build) (currently only `common.props`). |
| [build/common.props](../build/common.props) | Sets `LangVersion` to `11.0` and enables `Nullable` across projects, sets `ContinuousIntegrationBuild` when `GITHUB_ACTIONS` is `true`, and attaches `GitVersion.MsBuild`. |
| [src/Directory.Packages.props](../src/Directory.Packages.props) | Central Package Management for all NuGet versions, with transitive pinning disabled. |
| [src/nuget.config](../src/nuget.config) | Configures nuget.org and the BUTR GitHub Packages feed (including feed credentials), with package source mapping allowing all packages from both feeds. |
| [GitVersion.yml](../GitVersion.yml) | Configures the `GitHubFlow/v1` workflow, `MajorMinorPatch` assembly versioning, and next version `3.0.0`. |
| [.editorconfig](../.editorconfig) | Formatting rules for C# and project files (see [Code style and checks](#code-style-and-checks)). |

Individual projects can override a centrally managed version with `VersionOverride`. For example, [CrashReport.v13](../src/BUTR.Site.NexusMods.Server.CrashReport.v13/BUTR.Site.NexusMods.Server.CrashReport.v13.csproj) pins `BUTR.CrashReport.Bannerlord.Parser` to `13.0.0.82` while the central version is `14.0.0.112`.

### Target frameworks and language versions

| Projects | Target | `LangVersion` |
| --- | --- | --- |
| Authentication, Server.Tests | `net10.0` | 11.0 (from `common.props`) |
| Application, Domain, Domain.Primitives, Querying, Server.Persistence, Server.CrashReport.v13, Server.CrashReport.v14 | `net10.0` | `latest` |
| Server | `net10.0` | `preview` |
| DependencyInjection, DependencyInjection.Analyzer | `netstandard2.0` | `latest` |
| Domain.SourceGenerator, Server.Persistence.SourceGenerator, Server.SourceGenerator | `netstandard2.0` | `preview` |
| WasmTools | `net11.0` | `latest` |

Because `Server.Tests` compiles as C# 11, tests cannot use C# 12 features such as primary constructors or collection expressions. Its project file also strips the `Microsoft.AspNetCore.OpenApi.SourceGenerators` analyzer pulled in via the Server reference, since that generator emits C# 12 syntax.

### Source generators and build steps

| Generator or package | Used by | What it produces |
| --- | --- | --- |
| [DependencyInjection.Analyzer](../src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/SourceGenerator.cs) | Application, Server.Persistence, Server | Generates a `ConfigureServices_<AssemblyName>()` extension registering classes marked with `[ScopedService<T>]`, `[SingletonService<T>]`, `[TransientService<T>]`, or `[HostedService]`. Unrecognized lifetime attributes produce error `BUTRDI001`. |
| [Domain.SourceGenerator](../src/BUTR.Site.NexusMods.Domain.SourceGenerator/IdentityEqualityGenerator.cs) | Domain | Generates equality members for partial entity classes based on members marked `[IsIdentity]`. |
| [Server.Persistence.SourceGenerator](../src/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator/ApplyEntityConfigurationsGenerator.cs) | Server.Persistence | Generates `EntityConfigurations.g.cs`, invoked by `modelBuilder.ApplyEntityConfigurations`. |
| [Server.SourceGenerator](../src/BUTR.Site.NexusMods.Server.SourceGenerator/WebJsonContextGenerator.cs) | Server | Generates `WebJsonSerializableHints.g.cs`, containing a commented list of `[JsonSerializable]` attributes for controller payloads and `[FromBody]` types to copy manually into the serializer context. |
| `Mediator.SourceGenerator` | Application | Generates command and query dispatch code (`AddMediator` emits types as `internal`). |
| `Vogen` | Domain.Primitives, Server.Persistence | Generates value object types and the EF Core converters registered in `VogenEfCoreConverters`. |
| `Microsoft.AspNetCore.OpenApi`, `Microsoft.Extensions.ApiDescription.Server` | Server | Rewrites `src/BUTR.Site.NexusMods.Server.json` on every build (`OpenApiGenerateDocumentsOnBuild` is `true` with output directed to `src/`). |
| `ILRepack`, `ILRepack.FullAuto` | Server.CrashReport.v13, Server.CrashReport.v14 | Merges referenced assemblies into the project output; the `ExcludeAssembliesFromILRepack` target lists assemblies kept separate. |

`Meziantou.Analyzer` and `NetFabric.Hyperlinq.Analyzer` have versions pinned in `Directory.Packages.props`, but no project references them, so they do not run.

### Suppressed warnings

| Warning | Project | Reason |
| --- | --- | --- |
| `MSG0005` | Application | Some domain events are published without a dedicated handler. |
| `1591` | Server | Suppresses missing XML documentation comment warnings while `GenerateDocumentationFile` is `true`. |
| EF Core `SensitiveDataLoggingEnabledWarning`, `ModelValidationKeyDefaultValueWarning` | [BaseAppDbContext](../src/BUTR.Site.NexusMods.Server.Persistence/Repository/BaseAppDbContext.cs) | Runtime EF Core warnings ignored in `OnConfiguring`. |

## Database and EF Core

See [persistence.md](persistence.md) for units of work, tenant scoping, and eventing, and [Add a migration](#add-a-migration) for the step-by-step migration workflow.

### Contexts and the design-time factory

[BaseAppDbContext](../src/BUTR.Site.NexusMods.Server.Persistence/Repository/BaseAppDbContext.cs) owns all migrations. Because `AppDbContextRead` and `AppDbContextWrite` derive from it, `dotnet-ef` discovers three contexts and requires `--context BaseAppDbContext` on every command. Each migration carries `[DbContext(typeof(BaseAppDbContext))]` and updates `BaseAppDbContextModelSnapshot`.

[DesignTimeDbContextFactory.cs](../src/BUTR.Site.NexusMods.Server.Persistence/DesignTimeDbContextFactory.cs) constructs `BaseAppDbContext` through `AddPersistence()` using a dummy data source without opening a database connection. This lets `dotnet-ef` use `Server.Persistence` as its own startup project instead of booting the full server host.

Migrations live in [Server.Persistence/Migrations](../src/BUTR.Site.NexusMods.Server.Persistence/Migrations), and applied migrations are recorded in `ef.ef_migrations_history`.

### Migration rules

- **Never edit an applied migration.** `MigrateAsync` only runs migrations absent from `ef.ef_migrations_history`, so edits to an already-applied migration are ignored on existing databases. Put every schema change (including a new column) in a new migration, and check `ef.ef_migrations_history` on every target database before modifying a recent migration.
- **Update enum check constraints.** `OnConfiguring` calls `UseAllCheckConstraints()` from `EFCore.CheckConstraints`, which generates a `BETWEEN` constraint for enum columns (for example, `CK_mod_mod_provider_type_Enum` checking `mod_provider_type BETWEEN 0 AND 3` in the `Initial` migration). Adding a new enum member requires a migration that updates the constraint, or PostgreSQL will reject rows using that value.
- **Register Vogen converters.** Any Vogen type stored in a database column needs an `[EfCoreConverter<T>]` entry in [VogenEfCoreConverters.cs](../src/BUTR.Site.NexusMods.Server.Persistence/Extensions/VogenEfCoreConverters.cs) (registered in `ConfigureConventions`). Nullable Vogen properties also require an explicit `Properties<T?>().HaveConversion<...>()` call in `ConfigureConventions`.

## Tests

### Backend tests

The backend test project ([BUTR.Site.NexusMods.Server.Tests](../src/BUTR.Site.NexusMods.Server.Tests)) targets `net10.0` with C# 11 and uses xUnit 2.9.3, Moq 4.21.0, `Microsoft.NET.Test.Sdk`, and `coverlet.collector`. `GlobalUsings.cs` imports `Xunit`, and both Server and Application grant access to `internal` types via `InternalsVisibleTo`.

Run the full backend test suite or filter to a single class or test:

```bash
dotnet test src/BUTR.Site.NexusMods.Server.Tests
dotnet test src/BUTR.Site.NexusMods.Server.Tests --filter "FullyQualifiedName~NexusModsGameDomainMirrorTests"
dotnet test src/BUTR.Site.NexusMods.Server.Tests --filter "FullyQualifiedName~PagingOrderTests.WithSort_BreaksTiesByUniqueKey"
```

No workflow in `.github/workflows` runs backend tests automatically.

The suite runs completely offline without a real database, Testcontainers, or the EF Core in-memory provider:

- Persistence tests build the EF Core model against a dummy `NpgsqlDataSource` connection string (which never connects) and assert on the generated SQL.
- Querying tests run filtering and sorting directly against in-memory `IQueryable` collections.
- Hosting tests bind options from in-memory configuration.

Common test helpers:

- [StubHttpMessageHandler.cs](../src/BUTR.Site.NexusMods.Server.Tests/StubHttpMessageHandler.cs) returns canned responses for `HttpClient` requests on both the synchronous and asynchronous send paths.
- Moq `Mock.Of<T>()` stubs unused dependencies such as `ITenantContextAccessor`.
- Persistence test classes define local fixtures with a fake `INpgsqlDataSourceProvider` (for example, `ModelBuildFixture`).

Test coverage by area:

| Area | Files | What the tests verify |
| --- | --- | --- |
| ApiResults | `ApiResultActionResultTypeMapperTests`, `ApiResultProblemDetailsWriterTests` | Mapping from `ApiResult` return types and problem details serialization. |
| AppUser | `AccountMergeTicketStoreTests`, `TokenGeneratorTests` | Merge tickets are single-use, bound to one account, and expire; token refreshes preserve expiry and UID. |
| CrashReport | 5 files | NUL character removal, retry delays and attempt caps, diagnostics endpoint version rules, natural game version sorting, and tenant resolution in `ReportsController`. |
| Csv | `ExportOutputFormatterTests` | CSV output formatter behavior. |
| Eventing | `ApiKeyTokenTests`, `EventPublisherTests`, `WebhookSignatureTests` | API key format and hash comparison, before-commit and after-commit handlers, and webhook HMAC signatures. |
| GitHub | 4 files | `fixes fp:` parsing, merged pull request resolution, webhook delivery ID handling, and webhook signature verification. |
| Hosting | 4 files | Status 499 on client abort, plus `Cors`, `Oltp`, and `ForwardedHeaders` options validation. |
| Notifications | 5 files | Delivery triggers, Discord message length limits and timeouts, email confirmation delivery, delivery results, and outbox rows. |
| Persistence | 6 files | EF model construction and backing field discovery; single-SQL-query translation for deferred paging, group search heal, notification recipients, and window totals; preserving the ambient tenant when opening a unit of work for an explicit tenant. |
| Querying | `FilterParsingTests`, `PagingOrderTests` | Malformed filter inputs are skipped safely; paging order remains stable. |
| Steam | `SteamOwnershipServiceTests`, `SteamRegistrationTicketStoreTests` | OpenID assertions must target this site, link nonces belong to a single account, and registration tickets are single-use. |
| Streams | `HttpRangeStreamTests`, `HttpRangeStreamFailureTests`, `LengthLimitedStreamTests` | Range reads over a CDN, CDN failure classification, and size limits on decompressed manifests. |
| Mod processing | `ModDisconnectTests`, `ModProcessingGateTests`, `ModProcessingRunTests` | Disconnect cleanup policy, listing fetch gating, and run result counting. |
| Parsers | `ModuleManifestParserTests`, `NexusModsModFileParserTests` | Manifest matching and parsing for Bannerlord, BepInEx, Terraria, Stardew Valley, and RimWorld; HTTP request counts per file and fallback to the original upload. |
| JSON round trip | `NexusModsApiClientTests` | Vogen-typed v1 client payloads deserialize through their source-generated context (catches missing `[JsonSerializable(typeof(int))]` before runtime). |
| Nexus Mods v3 client | `NexusModsApiV3ClientTests` | v3 payload parsing and failure classification. |
| Tenant mirror guard | `NexusModsGameDomainMirrorTests` | `NexusModsGameDomain.Values` stays in bidirectional sync with enabled `TenantId.Values`. |
| Enum mirror guard | `IntegrationTypeTests` | `IsLoginCapable` stays in sync with `AuthenticationProviderType`. |
| UserRef | `UserRefTests` | `UserRef.From` maps every integration type. |

### Frontend tests

Run these commands from `src/frontend` (see [frontend.md](frontend.md) for the test setup):

```bash
pnpm test         # Vitest, once
pnpm test:watch   # Vitest in watch mode
pnpm e2e          # Playwright against the dev server in demo mode
pnpm typecheck
pnpm lint
pnpm format:check
```

## Live-test stack

The live-test stack runs the server against a throwaway PostgreSQL database while mocking every external dependency, letting you verify changes end to end without touching production data. See [SKILL.md](../.claude/skills/live-test/SKILL.md) for the full guide, helper functions, and mock definitions.

### What it starts

[livetest.sh](../.claude/skills/live-test/scripts/livetest.sh) creates the `butr-livetest` container network and four containers:

| Container | Image | Host port | Role |
| --- | --- | --- | --- |
| `butr-livetest-pg` | `postgres:17-alpine` | 25432 | Empty database `site`. |
| `butr-livetest-mail` | `axllent/mailpit` | 28025 (web UI) | Mail sink for confirmation and notification emails. |
| `butr-livetest-mitm` | `mitmproxy/mitmproxy` | none | Outbound proxy running [mocks.py](../.claude/skills/live-test/mocks/mocks.py) for all server HTTP traffic. |
| `butr-livetest-app` | `aspnet:10.0`, or `LIVETEST_IMAGE` | 29008 | Server published with `-c Release`. |

`mocks.py` handles requests to `api.nexusmods.com`, `users.nexusmods.com`, `steamcommunity.com`, `api.steampowered.com`, `discord.com`, `github.com`, `api.github.com`, and `auth.gog.com`, along with fake hosts for the crash reporter (`report.livetest.invalid`), the CDN, OTLP export, and webhook receivers. Any other host returns 503 so tests cannot reach live external services, and every intercepted request is recorded in `calls.log`.

The server loads dummy configuration from [appsettings.LiveTest.json](../.claude/skills/live-test/config/appsettings.LiveTest.json). At container startup, [start.sh](../.claude/skills/live-test/config/start.sh) trusts the mitmproxy CA, applies per-test overrides from `livetest.env`, and copies the dummy settings to `appsettings.<environment>.json`. The publish step deletes `appsettings.Development.json` and the example file from the published output.

Because the stack runs a Release build, scheduled Quartz jobs fire during test runs and write entries to `quartz_log`.

### How to run it

Run all commands from the repository root:

```bash
bash .claude/skills/live-test/scripts/livetest.sh up                # publish, start, wait for the API
bash .claude/skills/live-test/scripts/livetest.sh up --no-build     # reuse the last publish
bash .claude/skills/live-test/scripts/livetest.sh test              # every suite
bash .claude/skills/live-test/scripts/livetest.sh test crashreports security
bash .claude/skills/live-test/scripts/livetest.sh reset             # new empty database, mock state cleared
bash .claude/skills/live-test/scripts/livetest.sh psql "SELECT 1"
bash .claude/skills/live-test/scripts/livetest.sh logs 200
bash .claude/skills/live-test/scripts/livetest.sh down              # remove containers, network, and .livetest/
```

The script also supports `status`, `restart-app`, `browser`, and `stop-browser`, and honors `LIVETEST_ENGINE`, `LIVETEST_IMAGE`, `LIVETEST_APP_PORT`, `LIVETEST_PG_PORT`, `LIVETEST_MAIL_PORT`, `LIVETEST_ENVIRONMENT`, and `LIVETEST_STATE`. Stack state lives in `.livetest/` (ignored by Git), and each test suite resets the stack before running.

### Test suites

| Suite | What it covers |
| --- | --- |
| [api.py](../.claude/skills/live-test/tests/api.py) | Sends valid and malformed inputs to every GET endpoint in the OpenAPI document, failing on any 5xx and checking missing IDs and quiet 404s. |
| [crashreports.py](../.claude/skills/live-test/tests/crashreports.py) | Crash report ingestion, webhooks and recipients, Discord message size limits, NUL bytes in content, per-file outages, nightly heal, and GitHub auto-resolve. |
| [database.py](../.claude/skills/live-test/tests/database.py) | Paging, filtering, sort order, page overflow, and ambient tenant isolation. |
| [frontend.py](../.claude/skills/live-test/tests/frontend.py) | Backend behavior for frontend scenarios (first Steam sign-in, refresh header) plus a seeded fixture for browser checks. |
| [host.py](../.claude/skills/live-test/tests/host.py) | Legacy public routes, crash report links, OTLP export, Production CORS, and trusted proxies. |
| [modproviders.py](../.claude/skills/live-test/tests/modproviders.py) | Nexus Mods and Steam Workshop processing under failed listings, rate-limit headers, CDN failures, mirrors that ignore Range headers, and stalled downloads. |
| [quartz.py](../.claude/skills/live-test/tests/quartz.py) | Verifies each Quartz log row receives a distinct ID and timestamp from database defaults. |
| [security.py](../.claude/skills/live-test/tests/security.py) | Claims, token refresh, logout, confirmation emails, API key limits, Steam assertions, account merges, link nonces, Discord linked roles, escaping, and rate limits. |

[livetest.py](../.claude/skills/live-test/tests/livetest.py) is a shared helper module used by the suites rather than an executable suite itself.

## Code style and checks

### C# code

[.editorconfig](../.editorconfig) enforces these conventions:

- Indentation: 4 spaces in C# files, 2 spaces in `.csproj` files.
- Braces: Allman style, with opening braces and `else`, `catch`, and `finally` on new lines.
- Imports: `using` directives outside the namespace, `System` directives not sorted first, and blank lines separating import groups.
- Final newlines: omitted in C# and project files.

Format the solution locally with:

```bash
dotnet format src/BUTR.Site.NexusMods.sln
```

[dotnet-format.yml](../.github/workflows/dotnet-format.yml) also runs it on each push to `v3` and opens a pull request with any fixes.

### Frontend

- [.prettierrc.json](../src/frontend/.prettierrc.json): single quotes, semicolons, trailing commas everywhere, and 100-character line width. [.prettierignore](../src/frontend/.prettierignore) excludes generated code, the lockfile, and the `wasm` bundle.
- [eslint.config.js](../src/frontend/eslint.config.js): recommended rules from ESLint, typescript-eslint, and React Hooks. `react-refresh/only-export-components` warns while permitting `Route` exports for TanStack Router files. ESLint skips `dist`, `wasm`, the generated route tree, and `src/api/generated`.
- [CONVENTIONS.md](../src/frontend/CONVENTIONS.md): project rules for file layout, data access, components, and styling.

### Naming and layout conventions

- **HTTP routes and query parameters:** kebab-case via `ToKebabParameterTransformer` and `KebabQueryValueProviderFactory`.
- **JSON payloads:** camelCase properties and PascalCase enum member names, which the OpenAPI schema and generated clients rely on.
- **Database schema:** snake_case table and column names (for example, `mod_provider_type` and `ef_migrations_history`).
- **CQRS handlers:** commands live in `Application/<Feature>/Commands/<Name>/` as `<Name>Command.cs`, `<Name>CommandHandler.cs`, and (when needed) `<Name>CommandValidator.cs`; queries mirror this structure under `Queries/`.
- **Quartz jobs:** classes end in `Job` and live in [Server/Jobs](../src/BUTR.Site.NexusMods.Server/Jobs).

## CI and delivery

| File | Trigger | What it does | What it publishes |
| --- | --- | --- | --- |
| [backend-docker.yml](../.github/workflows/backend-docker.yml) | Push to `v3` touching `src/**` (excluding frontend, tests, and WasmTools), `build/**`, `GitVersion.yml`, `.dockerignore`, or the workflow; also manual. | Computes version with GitVersion 6.8.x, builds the [Dockerfile](../src/BUTR.Site.NexusMods.Server/Dockerfile) for `linux/amd64` and `linux/arm64` via Buildx with a GitHub Actions cache, then calls `deploy-self-hosted.yml`. | `ghcr.io/butr/sitenexusmods3` tagged `latest` and the full commit SHA, with provenance and an SBOM. |
| [deploy-self-hosted.yml](../.github/workflows/deploy-self-hosted.yml) | Called by `backend-docker.yml`, or manual. | Connects via SSH to the `self-hosted-backend` environment host, pulls the new image, and runs `docker stack deploy` using `/deploy/sitenexusmods3/docker-compose.yml`. | Updated deployment of the `sitenexusmods3` stack. |
| [dotnet-format.yml](../.github/workflows/dotnet-format.yml) | Push to `v3` touching `src/**` (excluding frontend), `.editorconfig`, or the workflow; also manual. | Installs .NET SDK `11.0.x` and runs `dotnet format` on the solution. | A pull request from `code-formatting/v3` when formatting changed anything. |
| [frontend.yml](../.github/workflows/frontend.yml) | Push to `v3` touching `src/frontend/**`, `src/BUTR.Site.NexusMods.Server.json`, or the workflow; also manual. | Installs Node 24 and pnpm, generates the API client, runs typecheck, lint, format check, Vitest, and Playwright (in demo mode), then builds for the domain root. | The `sitenexusmods` Cloudflare Pages project. |
| [.github/renovate.json](../.github/renovate.json) | Renovate GitHub App, on its own schedule. | Updates NuGet packages (nuget.org and the BUTR feed, which needs the `NUGET_KEY` secret in the Mend app settings), `global.json`, the server Docker base images, the frontend's pnpm packages, and GitHub Actions (pinned to commit digests). Groups the .NET runtime packages, base images, and SDK into one `.NET` PR. Keeps the v13 crash report parser and the DI analyzer's Roslyn pinned. Auto-merges patch and digest updates. | Pull requests and a Dependency Dashboard issue. |

v3 lives on the `v3` branch while `master` stays on v2, so every workflow triggers on `v3`. GitHub runs `schedule` and `repository_dispatch` triggers only from the default branch, so no v3 workflow uses them.

No workflow builds or tests the backend on pull requests; the backend image is built only after changes land on `v3`.

### Docker image

[Dockerfile](../src/BUTR.Site.NexusMods.Server/Dockerfile) builds from the repository root context. [.dockerignore](../.dockerignore) restricts the context to `build/` and `src/` while excluding the frontend, test project, WasmTools, OpenAPI document, build artifacts, and local settings or secrets.

To preserve layer caching, the build stage restores from project files before copying source code, then publishes in Release mode with `DisableGitVersionTask=true`, the version passed via the `VERSION` build argument, and OpenAPI generation disabled. The final image is based on `aspnet:10.0.15-noble-chiseled` (both base images are pinned by tag and digest) and runs as the non-root `app` user on port 8080. See [deployment.md](deployment.md) for runtime deployment details.

## Common tasks

### Add an API endpoint

See [server-api.md](server-api.md) for tenant and authorization attributes.

1. Create `Application/<Feature>/Commands/<Name>/` (or `Queries/<Name>/`).
2. Add a command or query record implementing `IAppCommand<TResult>`, `IAppCommand`, or `IAppQuery<TResult>`. Use Vogen types for IDs (for example, `RevokeApiKeyCommand(ApiKeyId)`).
3. Add an `internal sealed` handler implementing `IAppCommandHandler<TCommand, TResult>` (or the corresponding query handler interface) and returning a `Result`. The Mediator source generator discovers the handler automatically, so no manual DI registration is needed.
4. If input validation is required, add an `AbstractValidator<TCommand>` annotated with `[ScopedService<IValidator<TCommand>>]`. `ValidationBehavior` executes all registered validators before invoking the handler.
5. Add a controller action in [Server/Controllers](../src/BUTR.Site.NexusMods.Server/Controllers). Derive from `ApiControllerBase`, inject `ICommandDispatcher` or `IQueryDispatcher`, and return `ApiResult<T>` via `ApiOk(...)` (see [ApiKeysController.cs](../src/BUTR.Site.NexusMods.Server/Controllers/ApiKeysController.cs)).
6. If any route parameter uses a Vogen type, add a constraint class in [ValueObjectRouteConstraints.cs](../src/BUTR.Site.NexusMods.Server/Utils/Routing/ValueObjectRouteConstraints.cs) and register it in `ConstraintMap` in `Program.cs`.
7. Add the request and response types to [WebJsonSerializerContext.cs](../src/BUTR.Site.NexusMods.Server/WebJsonSerializerContext.cs) by copying the generated attributes from `WebJsonSerializableHints.g.cs`. HTTP JSON options place this context first in the resolver chain, whereas MVC JSON options do not include it (so some controller models, such as `ApiKeyModel`, are omitted).
8. Build the server to regenerate `src/BUTR.Site.NexusMods.Server.json`:

   ```bash
   dotnet build src/BUTR.Site.NexusMods.Server
   ```

9. Commit the updated `src/BUTR.Site.NexusMods.Server.json` (pushing it to `v3` triggers the frontend deployment workflow).
10. Regenerate the frontend API client:

    ```bash
    cd src/frontend
    pnpm api:generate
    ```

11. For GET endpoints with new query parameters, add sample values to `SCALARS` in [api.py](../.claude/skills/live-test/tests/api.py) so the `api` live-test suite exercises both valid and malformed inputs.

### Add a Vogen primitive

1. Add a `readonly partial record struct` annotated with `[ValueObject<TValue>]` to [Domain.Primitives](../src/BUTR.Site.NexusMods.Domain.Primitives). [VogenConfiguration.cs](../src/BUTR.Site.NexusMods.Domain.Primitives/VogenConfiguration.cs) automatically generates a `System.Text.Json` converter and a `TypeConverter` for every value object.
2. When shared helper behavior is needed, implement `IVogen<TType, TValue>` and optional interfaces such as `IHasRandomValueGenerator` (see [ApiKeyId.cs](../src/BUTR.Site.NexusMods.Domain.Primitives/ApiKeyId.cs)).
3. If the type maps to a database column, add `[EfCoreConverter<Domain.Primitives.YourType>]` to [VogenEfCoreConverters.cs](../src/BUTR.Site.NexusMods.Server.Persistence/Extensions/VogenEfCoreConverters.cs) so EF Core can discover the converter.
4. For nullable entity properties of this type, add a `Properties<YourType?>().HaveConversion<...>()` call in `BaseAppDbContext.ConfigureConventions`.
5. For text columns that should sort consistently with other identifiers, add `UseCollation("natural")` in `ConfigureConventions`.
6. If the type appears in a payload read by a source-generated `JsonSerializerContext`, add `[JsonSerializable(typeof(<underlying type>))]` to that context. Vogen resolves the underlying type from the context at runtime, so a missing entry will only surface at runtime.
7. Add a JSON round-trip test for the payload, following `NexusModsApiClientTests`.
8. If the type is used as a route parameter, register a route constraint (step 6 of [Add an API endpoint](#add-an-api-endpoint)).
9. If you added or altered a database column, [add a migration](#add-a-migration).

`VogenSchemaTransformer` automatically maps every Vogen type to its underlying primitive in the OpenAPI schema, so no manual OpenAPI configuration is required.

### Add a Quartz job

See [eventing-and-jobs.md](eventing-and-jobs.md) for the job catalog and outbox triggers.

1. Add an `internal sealed` class implementing `IJob` under [Server/Jobs](../src/BUTR.Site.NexusMods.Server/Jobs). Annotate it with `[DisallowConcurrentExecution]` (used by every existing job except `QuartzLogHistoryManagerExecutionLogsJob`).
2. Inject `IServiceScopeFactory` and open a tenant-scoped DI scope in `Execute` via `.WithTenant(context.GetTenant())`.
3. Dispatch a command through `ICommandDispatcher`. If `context.TrySetFailure(result, "<operation>")` returns `true`, return immediately.
4. Assign a short summary to `context.Result` and call `context.SetIsSuccess(true)` (see [EventingCleanupJob.cs](../src/BUTR.Site.NexusMods.Server/Jobs/EventingCleanupJob.cs) for a minimal example).
5. Register the job inside `AddQuartz` in `Program.cs` using one of the helpers from [QuartzConfigurationExtensions.cs](../src/BUTR.Site.NexusMods.Server/Extensions/QuartzConfigurationExtensions.cs):

   | Helper | Instances | Trigger |
   | --- | --- | --- |
   | `AddJob<T>(cron)` | One per value in `TenantId.Values` | Cron schedule |
   | `AddGlobalJob<T>(cron)` | One, under `TenantId.None` | Cron schedule |
   | `AddJob<T>()` | One per tenant | None (trigger manually) |
   | `AddGlobalJob<T>()` | One, under `TenantId.None` | None (trigger manually) |
   | `AddJobAtStartup<T>()` | One per tenant | Once on startup |
   | `AddGlobalJobAtStartup<T>()` | One, under `TenantId.None` | Once on startup |

6. In Debug builds, cron and startup triggers are parked, so trigger the job manually by sending `POST /api/v1/quartz/Triggers?job-id=<JobName>` as an administrator with the `Tenant` header (the live-test `run_job` helper calls the same endpoint).

The Quartz job key group matches the tenant ID, with global jobs using group `0`.

### Add a migration

1. Update the entity or its configuration in `Server.Persistence` or `Domain`.
2. Check `ef.ef_migrations_history` in every database you target. If the latest migration has already been applied, do not modify it.
3. Generate a new migration:

   ```bash
   dotnet ef migrations add <Name> --project src/BUTR.Site.NexusMods.Server.Persistence --startup-project src/BUTR.Site.NexusMods.Server.Persistence --context BaseAppDbContext
   ```

4. Inspect the generated migration. If you added an enum member, verify that the migration updates the corresponding `CK_..._Enum` check constraint.
5. Start the server or run `livetest.sh reset` to apply the migration on startup.

See [persistence.md](persistence.md) for data model conventions and rules.
