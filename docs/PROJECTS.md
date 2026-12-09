# Repository overview

BUTR.Site.NexusMods is a multitenant platform for Mount & Blade II: Bannerlord modding, designed so additional games can run as separate tenants. It provides three main capabilities:

- Ingesting and grouping crash reports uploaded by players.
- Linking Nexus Mods and Steam Workshop mods to user accounts so mod authors can track crashes involving their mods.
- Hosting browser-based modding tools, including a localization parser and an assembly string editor.

The system consists of an ASP.NET Core backend (`src/BUTR.Site.NexusMods.sln`), a React frontend (`src/frontend`), and a PostgreSQL database.

## Backend projects (`src/`)

| Project | Purpose |
| --- | --- |
| `BUTR.Site.NexusMods.Server` | ASP.NET Core host containing API controllers, authentication wiring, Quartz jobs, background services, OpenAPI generation, the MCP endpoint, and the EF Core migrations runner. |
| `BUTR.Site.NexusMods.Application` | Application layer with command and query handlers organized by feature (`CrashReport`, `NexusModsMod`, `SteamWorkshop`, `GOG`, `Discord`, `GitHub`, `Notifications`, `Statistics`, etc.), validation, eventing, and dispatch behaviors. Commands accept Vogen primitives rather than raw strings. |
| `BUTR.Site.NexusMods.Domain` | Domain layer containing entities, domain events, enums, repository interfaces, result types, and tenant abstractions (`ITenantEntity`). |
| `BUTR.Site.NexusMods.Domain.Primitives` | Strongly typed Vogen value objects (`TenantId`, `CrashReportId`, `AppUserId`, `GameVersion`, etc.) shared across layers. Adding a new ID stored in the database requires a manual `[EfCoreConverter<T>]` registration in `Server.Persistence`. |
| `BUTR.Site.NexusMods.Server.Persistence` | EF Core and PostgreSQL implementation: entity configurations, migrations, interceptors, repositories, and Vogen value converters. |
| `BUTR.Site.NexusMods.Querying` | Dynamic `IQueryable` helpers for expression-tree filtering, sorting, and paging used by grid-style API endpoints. |
| `BUTR.Site.NexusMods.Authentication` | Shared authentication primitives: claim types, `AppIdentity`, authentication scheme defaults, and `AuthenticationProviderType`. |
| `BUTR.Site.NexusMods.Parsing` | Untrusted input parsing library: per-game manifest parsers, the Nexus Mods HTTP-range archive reader, the Steam depot reader, crash report size capping, NUL cleanup, version dispatch (`CrashReports/`), and the JSON contract shared with the parsing service. |
| `BUTR.Site.NexusMods.Parsing.Service` | Isolated minimal ASP.NET Core host (no secrets, no database) that runs `Parsing` and the crash report parsers over HTTP. Ships as its own Docker image; see [deployment.md](deployment.md#parsing-service). |
| `BUTR.Site.NexusMods.Server.CrashReport.v13` / `.v14` | Parsers for in-game crash uploader formats (v13 JSON; v14 JSON and legacy HTML), each merging its pinned `BUTR.CrashReport` package via ILRepack. They return the plain-data contract from `Parsing` and can run either in `Parsing.Service` or in-process inside `Server`. |
| `BUTR.Site.NexusMods.WasmTools` | Separate .NET WebAssembly project called by the frontend via `[JSExport]`. Runs browser-side assembly tools (parsing localization strings, extracting/editing hardcoded strings, and writing patched `.dll` files). Published separately (`dotnet publish`) into `src/frontend/wasm`. |
| `BUTR.Site.NexusMods.DependencyInjection` | Service registration attributes (`[ScopedService]`, `[SingletonService]`, `[TransientService]`, `[HostedService]`) used across backend projects. |
| `BUTR.Site.NexusMods.DependencyInjection.Analyzer` | Roslyn source generator and analyzer that emits DI registration code for the attributes above. |
| `BUTR.Site.NexusMods.Domain.SourceGenerator` | Source generator that emits identity-based equality members for domain entities. |
| `BUTR.Site.NexusMods.Server.Persistence.SourceGenerator` | Source generator that emits `ApplyEntityConfigurations` to register all EF Core entity configurations on the `DbContext`. |
| `BUTR.Site.NexusMods.Server.SourceGenerator` | Source generator (`WebJsonSerializableListGenerator`) that emits `[JsonSerializable]` hints to be copied into `WebJsonSerializerContext`. |
| `BUTR.Site.NexusMods.Server.Tests` | Test suite covering persistence, querying, eventing, API results, module manifest parsing, and tenant isolation guards. |

## Frontend (`src/frontend`)

The web client is a single-page application built with React 19, TypeScript, and Vite, using:

- TanStack Router for file-based routing (`pnpm generate:routes`)
- TanStack Query for server state and data fetching
- TanStack Table for data grids
- Tailwind CSS 4 for styling
- React Aria Components for accessible UI primitives

Orval generates the TypeScript API client from the server's OpenAPI specification. Build the `Server` project first to emit the updated OpenAPI JSON, then run `pnpm api:generate`. Unit tests run on Vitest and end-to-end tests use Playwright. See [CONVENTIONS.md](../src/frontend/CONVENTIONS.md) for frontend coding conventions.

The prebuilt `WasmTools` .NET WebAssembly runtime lives under `src/frontend/wasm/` and is bundled by Vite into a web-worker chunk for the browser-based assembly tools.

## Other directories

- `build/`: Shared MSBuild properties (`common.props`).
- `docs/`: Project documentation.
- `.github/workflows/`: CI workflows for backend Docker builds and deploys, frontend Cloudflare Pages deploys, and `dotnet format` checks. They all trigger on the `v3` branch.

## Multitenancy

Each game is a tenant partitioned by `TenantId` (`Domain.Primitives`). Game-specific behavior is supplied through keyed DI services (`GetKeyedService<T>(tenant)`), where a `null` service indicates that the tenant does not support that capability. `TenantId.Values` defines five games, while `TenantId.PublicValues` currently includes only Bannerlord, keeping the other tenants restricted to staff.

See [README.md](README.md) for the full documentation index.
