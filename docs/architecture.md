# Backend architecture

The backend is an ASP.NET Core application in [`src/BUTR.Site.NexusMods.sln`](../src/BUTR.Site.NexusMods.sln) backed by PostgreSQL. Controllers translate each HTTP request into a command or query and dispatch it through a source-generated mediator to a single handler. Handlers access the database through a unit of work and return a `Result`, which the controller maps to an HTTP response.

For a short summary of each project, see [PROJECTS.md](PROJECTS.md).

## Contents

- [Projects and dependencies](#projects-and-dependencies)
- [Build settings](#build-settings)
- [The path of a request](#the-path-of-a-request)
- [Command and query base types](#command-and-query-base-types)
- [Result types and error mapping](#result-types-and-error-mapping)
- [Validation](#validation)
- [Service registration](#service-registration)
- [Source generators](#source-generators)
- [Multitenancy](#multitenancy)
- [Application/Shared](#applicationshared)
- [Related topics](#related-topics)
- [Directories with no tracked source](#directories-with-no-tracked-source)

## Projects and dependencies

The solution has four runtime layers: `Domain` and `Domain.Primitives` hold the domain model, `Application` holds the use cases, `Server.Persistence` implements data access, and `Server` is the host that wires them together. Three source generators and one analyzer project run at compile time.

| Project | Target | Project references |
| --- | --- | --- |
| [Domain.Primitives](../src/BUTR.Site.NexusMods.Domain.Primitives/BUTR.Site.NexusMods.Domain.Primitives.csproj) | net10.0 | none (package: Vogen) |
| [Authentication](../src/BUTR.Site.NexusMods.Authentication/BUTR.Site.NexusMods.Authentication.csproj) | net10.0 | Domain.Primitives |
| [Domain](../src/BUTR.Site.NexusMods.Domain/BUTR.Site.NexusMods.Domain.csproj) | net10.0 | Domain.Primitives, Domain.SourceGenerator (analyzer) |
| [Querying](../src/BUTR.Site.NexusMods.Querying/BUTR.Site.NexusMods.Querying.csproj) | net10.0 | Domain |
| [Parsing](../src/BUTR.Site.NexusMods.Parsing/BUTR.Site.NexusMods.Parsing.csproj) | net10.0 | Domain.Primitives |
| [Server.CrashReport.v13](../src/BUTR.Site.NexusMods.Server.CrashReport.v13/BUTR.Site.NexusMods.Server.CrashReport.v13.csproj) | net10.0 | Parsing (compile only) |
| [Server.CrashReport.v14](../src/BUTR.Site.NexusMods.Server.CrashReport.v14/BUTR.Site.NexusMods.Server.CrashReport.v14.csproj) | net10.0 | Parsing (compile only) |
| [Parsing.Service](../src/BUTR.Site.NexusMods.Parsing.Service/BUTR.Site.NexusMods.Parsing.Service.csproj) | net10.0 | Parsing, Server.CrashReport.v13, Server.CrashReport.v14 |
| [Application](../src/BUTR.Site.NexusMods.Application/BUTR.Site.NexusMods.Application.csproj) | net10.0 | Authentication, DependencyInjection, Domain, Parsing, Querying, Server.CrashReport.v13, Server.CrashReport.v14, DependencyInjection.Analyzer (analyzer) |
| [Server.Persistence](../src/BUTR.Site.NexusMods.Server.Persistence/BUTR.Site.NexusMods.Server.Persistence.csproj) | net10.0 | DependencyInjection, Domain, Querying, DependencyInjection.Analyzer (analyzer), Server.Persistence.SourceGenerator (analyzer) |
| [Server](../src/BUTR.Site.NexusMods.Server/BUTR.Site.NexusMods.Server.csproj) | net10.0 | Application, Authentication, DependencyInjection, Domain, Server.Persistence, DependencyInjection.Analyzer (analyzer), Server.SourceGenerator (analyzer) |
| [Server.Tests](../src/BUTR.Site.NexusMods.Server.Tests/BUTR.Site.NexusMods.Server.Tests.csproj) | net10.0 | Server, Parsing.Service |
| [DependencyInjection](../src/BUTR.Site.NexusMods.DependencyInjection/BUTR.Site.NexusMods.DependencyInjection.csproj) | netstandard2.0 | none |
| [DependencyInjection.Analyzer](../src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/BUTR.Site.NexusMods.DependencyInjection.Analyzer.csproj) | netstandard2.0 | none |
| [Domain.SourceGenerator](../src/BUTR.Site.NexusMods.Domain.SourceGenerator/BUTR.Site.NexusMods.Domain.SourceGenerator.csproj) | netstandard2.0 | none |
| [Server.Persistence.SourceGenerator](../src/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator.csproj) | netstandard2.0 | none |
| [Server.SourceGenerator](../src/BUTR.Site.NexusMods.Server.SourceGenerator/BUTR.Site.NexusMods.Server.SourceGenerator.csproj) | netstandard2.0 | none |
| [WasmTools](../src/BUTR.Site.NexusMods.WasmTools/BUTR.Site.NexusMods.WasmTools.csproj) | net11.0 | none |

All project names start with `BUTR.Site.NexusMods.`; the table omits that prefix.

```mermaid
flowchart TD
    Server --> Application
    Server --> Persistence["Server.Persistence"]
    Server --> Authentication
    Server --> Domain
    Server --> DI["DependencyInjection"]
    Tests["Server.Tests"] --> Server
    Tests --> MPS["Parsing.Service"]
    MPS --> MP["Parsing"]
    MPS --> CR13
    MPS --> CR14
    Application --> MP
    MP --> Primitives
    Application --> Authentication
    Application --> Domain
    Application --> Querying
    Application --> DI
    Application --> CR13["Server.CrashReport.v13"]
    Application --> CR14["Server.CrashReport.v14"]
    Persistence --> Domain
    Persistence --> Querying
    Persistence --> DI
    Querying --> Domain
    CR13 -. compile only .-> MP
    CR14 -. compile only .-> MP
    Domain --> Primitives["Domain.Primitives"]
    Authentication --> Primitives

    DIGen["DependencyInjection.Analyzer"] -. generator .-> Server
    DIGen -. generator .-> Application
    DIGen -. generator .-> Persistence
    SrvGen["Server.SourceGenerator"] -. generator .-> Server
    PerGen["Server.Persistence.SourceGenerator"] -. generator .-> Persistence
    DomGen["Domain.SourceGenerator"] -. generator .-> Domain
```

### Layer boundaries

- **Persistence isolation:** `Application` does not reference `Server.Persistence`. Handlers depend only on the interfaces in `Domain` (`IUnitOfWorkFactory`, `IUnitOfRead`, and `IUnitOfWrite`), and `Server` connects the two layers at startup.
- **Framework and ORM references:** Both `Application` and `Server.Persistence` carry a framework reference to `Microsoft.AspNetCore.App` (for example, [ExceptionToProblemDetails](../src/BUTR.Site.NexusMods.Application/Shared/Services/ExceptionToProblemDetails.cs) in `Application` uses `ProblemDetailsFactory` and `IHttpContextAccessor`). `Application` and `Querying` also reference EF Core Relational so handlers can compose `IQueryable` queries with operators such as `Include` and `ToListAsync`.
- **Browser tooling:** `WasmTools` sits outside the solution file and compiles into a browser WebAssembly bundle for the frontend. See its [project file](../src/BUTR.Site.NexusMods.WasmTools/BUTR.Site.NexusMods.WasmTools.csproj) for the publish steps.

### Untrusted input and parsing isolation

Code that downloads or parses untrusted content is split out of the core domain so it can run in an isolated process without secrets or database access:

- **`Parsing`:** Contains the mod manifest parsers, Nexus Mods archive reader, Steam depot reader, JSON wire contracts, and `CrashReportReader` (in the `CrashReports` folder and namespace) for crash report version dispatch, size capping, and NUL cleanup.
- **`Parsing.Service`:** A separate Native AOT host with its own Docker image that exposes `Parsing` and the crash report parsers over HTTP without secrets or a database. `Application` calls it through `IParsingClient`: over HTTP when `Parsing:Endpoint` is configured, or in-process otherwise. The main server image does not include `Parsing.Service`. See [deployment.md](deployment.md#parsing-service).
- **`Server.CrashReport.v13` and `Server.CrashReport.v14`:** Each project pins a different `BUTR.CrashReport.Bannerlord.Parser` version (`13.0.0.82` and `14.0.0.112`) and merges it with ILRepack while excluding shared assemblies (`Parsing`, `Domain.Primitives`) via `ExcludeAssembliesFromILRepack`. Despite the `Server.` prefix, neither references `Domain`, so `Parsing.Service` can run them and emit `Parsing`'s plain-data contract. Because the dependency runs from the crash report projects to `Parsing`, `Parsing.Service` and `Application` each pass the three parse functions to `CrashReportReader`, and `Application` maps the plain-data output to entities (`CrashReportParseResults`). See [crash-reports.md](crash-reports.md#parsing-in-the-parsing-service).

## Build settings

### Shared props and language versions

[src/Directory.Build.props](../src/Directory.Build.props) and [src/Directory.Build.targets](../src/Directory.Build.targets) import all `build/*.props` and `build/*.targets` files. Currently `build/` contains only [common.props](../build/common.props), which sets three defaults across every project:

- `LangVersion` 11.0 and nullable reference types.
- `ContinuousIntegrationBuild` when building on GitHub Actions.
- A `GitVersion.MsBuild` package reference for version numbers.

Most projects override `LangVersion` to `latest` or `preview`. `Server.Tests` keeps the C# 11 default and removes the `Microsoft.AspNetCore.OpenApi.SourceGenerators` analyzer because that generator emits C# 12 syntax.

### Central package management

[src/Directory.Packages.props](../src/Directory.Packages.props) enables central package management (`ManagePackageVersionsCentrally`), so project files omit package versions. A handful of projects set `VersionOverride`:

- `BUTR.CrashReport.Bannerlord.Parser` in `Server.CrashReport.v13` (`13.0.0.82`) and `Server.CrashReport.v14` (`14.0.0.112`).
- `Microsoft.CodeAnalysis.CSharp` `4.8.0` in `DependencyInjection.Analyzer`.
- `SteamKit2` `4.0.0-beta.2` in `Parsing.Service` (`Server` and `Parsing` stay on the central `3.5.0`, while `Server.Tests` resolves the beta through its reference to `Parsing.Service`).

### Native AOT compatibility

`Parsing.Service` is published as Native AOT only inside its Dockerfile (`-p:PublishAot=true`), so local `dotnet build` and `dotnet publish` runs do not require a native toolchain. `Parsing` and `Parsing.Service` set `IsAotCompatible`, and `Parsing.Service` enables the request delegate and configuration binding source generators so every regular build exercises the same generated code used by AOT.

Code in these projects must follow two rules:

- **Zero trim or AOT warnings (`IL2xxx`, `IL3xxx`).** Any warning points to code that breaks in the AOT image even though JIT builds and tests still pass. Use source-generated JSON contexts instead of reflection-based `JsonSerializer` calls. The crash report projects follow the same rule by reading through a `JsonTypeInfo` from their source-generated `SerializerContext`, even though they do not set `IsAotCompatible` (their upstream parser and HtmlAgilityPack lack annotations).
- **Settable properties on bound options classes.** Configuration classes bound by the generated binder must use `set` rather than `init` properties; the generator skips `init` properties without warning, leaving the setting at its default value.

### OpenAPI generation

The `Server` project enables `OpenApiGenerateDocumentsOnBuild` and writes the generated spec to [src/BUTR.Site.NexusMods.Server.json](../src/BUTR.Site.NexusMods.Server.json) on every build. The frontend generates its API client from this tracked file.

## The path of a request

Every API call follows the same pipeline. The diagram shows a command, and queries follow the same route through `IQueryDispatcher`.

```mermaid
flowchart LR
    A["HTTP request"] --> B["Middleware<br/>TenantMiddleware, authentication,<br/>TenantAccessMiddleware"]
    B --> C["Controller action"]
    C --> D["ICommandDispatcher /<br/>IQueryDispatcher"]
    D --> E["IMediator<br/>(source-generated)"]
    E --> F["Pipeline behaviors<br/>ExceptionToResultBehavior,<br/>ValidationBehavior"]
    F --> G["Handler"]
    G --> H["IUnitOfWorkFactory"]
    H --> I["UnitOfRead / UnitOfWrite"]
    I --> J[("PostgreSQL")]
    G -- "Result" --> C
    C -- "ApiOk(Result)" --> K["ApiResult<br/>+ IExceptionToProblemDetails"]
    K --> L["HTTP response"]
```

1. Middleware configured in [Program.cs](../src/BUTR.Site.NexusMods.Server/Program.cs) resolves the tenant, authenticates the caller, and checks tenant access. See [server-api.md](server-api.md) for the full middleware pipeline.
2. A controller action inheriting from [ApiControllerBase](../src/BUTR.Site.NexusMods.Server/Controllers/ApiControllerBase.cs) constructs a command or query record.
3. The action calls [ICommandDispatcher](../src/BUTR.Site.NexusMods.Application/Dispatch/ICommandDispatcher.cs) or [IQueryDispatcher](../src/BUTR.Site.NexusMods.Application/Dispatch/IQueryDispatcher.cs). Both [CommandDispatcher](../src/BUTR.Site.NexusMods.Application/Dispatch/CommandDispatcher.cs) and [QueryDispatcher](../src/BUTR.Site.NexusMods.Application/Dispatch/QueryDispatcher.cs) are thin wrappers that forward the message to `IMediator.Send`.
4. `IMediator` is generated at compile time by `Mediator.SourceGenerator`, avoiding runtime reflection during dispatch. [Registrations.cs](../src/BUTR.Site.NexusMods.Application/Registrations.cs) configures it with a scoped lifetime and internal generated types under the `BUTR.Site.NexusMods.Application` namespace.
5. Two pipeline behaviors wrap every handler: `AddApplication` registers [ExceptionToResultBehavior](../src/BUTR.Site.NexusMods.Application/Behaviors/ExceptionToResultBehavior.cs) as a singleton, followed by [ValidationBehavior](../src/BUTR.Site.NexusMods.Application/Behaviors/ValidationBehavior.cs) as scoped.
6. The handler opens a unit of read or write from `IUnitOfWorkFactory`, performs its work, and disposes the unit of work when finished.
7. The handler returns a `Result` or `Result<T>`, and the controller passes it to `ApiOk` to build an [ApiResult](../src/BUTR.Site.NexusMods.Server/ApiResults/ApiResult.cs).

Quartz background jobs use the same dispatchers. For example, [CrashReportProcessorJob](../src/BUTR.Site.NexusMods.Server/Jobs/CrashReportProcessorJob.cs) creates a service scope, binds the tenant with `WithTenant`, and dispatches `ProcessCrashReportsCommand`.

### Command example: rename a mod

`POST api/v1/user/mods/{modId}/rename` renames a mod owned by the caller:

1. [UserModsController.Rename](../src/BUTR.Site.NexusMods.Server/Controllers/UserModsController.cs) matches the route segment with the `modId` route constraint, binds it to a `ModId` primitive, and reads `RenameModRequest` from the body.
2. The action dispatches `new RenameModCommand(modId, request.Name)`, where [RenameModCommand](../src/BUTR.Site.NexusMods.Application/Mod/Commands/RenameMod/RenameModCommand.cs) is a record implementing `IAppCommand`.
3. `ValidationBehavior` runs [RenameModCommandValidator](../src/BUTR.Site.NexusMods.Application/Mod/Commands/RenameMod/RenameModCommandValidator.cs), which rejects an empty name or one longer than `ModName.MaxLength`. On failure, the behavior returns an `InvalidInputException` result and the handler does not run.
4. [RenameModCommandHandler](../src/BUTR.Site.NexusMods.Application/Mod/Commands/RenameMod/RenameModCommandHandler.cs) reads the tenant from `ITenantContextAccessor` and the caller from `ICurrentUserService`, then opens a write unit via `CreateUnitOfWrite()`.
5. The handler loads the `ModEntity` with `FirstOrThrowAsync` from [EntityQueryableExtensions](../src/BUTR.Site.NexusMods.Querying/EntityQueryableExtensions.cs), which throws `NotFoundException` if no row matches.
6. [ModOwnership.RequireOwnershipOrStaffAsync](../src/BUTR.Site.NexusMods.Application/Mod/ModOwnership.cs) throws `AccessDeniedException` if the caller is neither an owner nor staff.
7. Inside `ExecuteInTransactionAsync`, the handler calls `mod.Rename(...)`. [ModEntity.Rename](../src/BUTR.Site.NexusMods.Domain/Entities/ModEntity.cs) updates the name and records a `ModRenamedEvent`.
8. `SaveChangesAsync` on the unit of write harvests the event, writes the row, and commits the transaction (see [persistence.md](persistence.md#domain-events-and-the-write-lifecycle)).
9. The handler returns `Result.Success()`, and the controller returns an `ApiResult` with HTTP 200.

Exceptions thrown in steps 5 and 6 never reach the controller. `ExceptionToResultBehavior` catches each `DomainException` and turns it into a failed `Result`, which `ApiResult.FromResult` maps to HTTP 404 or 403.

### Query example: list the caller's mods

`GET api/v1/user/mods/paginated` returns one page of the caller's mods:

1. `UserModsController.Paginated` binds a [`PagingQuery<ModModel>`](../src/BUTR.Site.NexusMods.Application/Paging/PagingQuery.cs) from the query string and copies `Filters`, `Sorts`, `Page`, and `PageSize` into a [GetUserModsPaginatedQuery](../src/BUTR.Site.NexusMods.Application/Mod/Queries/GetUserModsPaginated/GetUserModsPaginatedQuery.cs).
2. The action calls `queryDispatcher.QueryAsync(...)`.
3. [GetUserModsPaginatedQueryHandler](../src/BUTR.Site.NexusMods.Application/Mod/Queries/GetUserModsPaginated/GetUserModsPaginatedQueryHandler.cs) implements `IPagingQueryHandler<GetUserModsPaginatedQuery, ModModel>` and opens a read unit via `CreateUnitOfRead()`.
4. The handler computes the accessible mod IDs with [UserModAccess.LinkedModIds](../src/BUTR.Site.NexusMods.Application/Shared/UserModAccess.cs) and composes an EF Core query over `ModEntity` with its required includes.
5. `PagingAsync` from [PagingQueryableExtensions](../src/BUTR.Site.NexusMods.Querying/PagingQueryableExtensions.cs) applies the filters, sorts, and page window, defaulting to sorting by `DisplayId` when no known sort is requested.
6. The handler runs a second query for crash report counts over the last 30 days, then maps the entities to `ModModel` rows.
7. The handler returns a `Paging<ModModel>`, which the controller wraps in `ApiResultPaging<ModModel>`.

## Command and query base types

| Type | File | Role |
| --- | --- | --- |
| `IAppCommand` | [IAppCommand.cs](../src/BUTR.Site.NexusMods.Application/Commands/IAppCommand.cs) | A Mediator `ICommand<Result>` with no return value. |
| `IAppCommand<TResult>` | same file | A Mediator `ICommand<Result<TResult?>>` that returns a value. |
| `IAppCommandHandler<TCommand>` and `IAppCommandHandler<TCommand, TResponse>` | [IAppCommandHandler.cs](../src/BUTR.Site.NexusMods.Application/Commands/IAppCommandHandler.cs) | Handler contracts for the two command shapes. |
| `IHasUserRef` | [IHasUserRef.cs](../src/BUTR.Site.NexusMods.Application/Commands/IHasUserRef.cs) | A command that identifies a user by `IntegrationType` and ID. `ToUserRef()` converts it into a [UserRef](../src/BUTR.Site.NexusMods.Application/UserRef.cs). |
| `HasUserRefCommandValidator<TCommand>` | [HasUserRefCommandValidator.cs](../src/BUTR.Site.NexusMods.Application/Commands/HasUserRefCommandValidator.cs) | Base validator for `IHasUserRef` commands; requires a GUID when the integration type is `None`. |
| `IAppQuery<TResult>` | [IAppQuery.cs](../src/BUTR.Site.NexusMods.Application/Queries/IAppQuery.cs) | A Mediator `IQuery<Result<TResult?>>`. |
| `IAppQueryHandler<TQuery, TResponse>` | [IAppQueryHandler.cs](../src/BUTR.Site.NexusMods.Application/Queries/IAppQueryHandler.cs) | Handler contract for queries. |
| `PagingQuery<TResult>` | [Paging/PagingQuery.cs](../src/BUTR.Site.NexusMods.Application/Paging/PagingQuery.cs) | Extends the Querying record [PagingQuery](../src/BUTR.Site.NexusMods.Querying/Paging/PagingQuery.cs) and implements `IAppQuery<Paging<TResult>?>`. |
| `IPagingQueryHandler<TQuery, TResponse>` | [IPagingQueryHandler.cs](../src/BUTR.Site.NexusMods.Application/Queries/IPagingQueryHandler.cs) | Handler contract for paged queries; returns `Result<Paging<TResponse>?>`. |

The Querying `PagingQuery` record carries `Filters`, `Sorts`, `Page`, and `PageSize` and parses the filter and sort strings, while [`Paging<T>`](../src/BUTR.Site.NexusMods.Querying/Paging/Paging.cs) holds `Items` and `Metadata`. Command identifiers are Vogen primitives such as `ModId`; controllers bind them from the route or request body so handlers always receive typed values.

## Result types and error mapping

[Result.cs](../src/BUTR.Site.NexusMods.Domain/Results/Result.cs) defines `Result` and `Result<T>`. A result succeeds when `Error` is null, and implicit conversions let handlers return a value, a `DomainException`, or a plain `Result` directly. A successful `Result<T>` requires a non-null value; passing null throws `ArgumentNullException`.

`ExceptionToResultBehavior` handles exceptions at the mediator pipeline boundary:

- Rethrows `OperationCanceledException` because cancellation is control flow.
- Converts any `DomainException` into a failed result.
- Logs any other exception and returns a `CriticalFailureException` result with the message `"An unexpected error occurred."`.
- Rethrows the exception if the response type has no implicit conversion from `DomainException`.

[ResultFactory](../src/BUTR.Site.NexusMods.Application/Behaviors/ResultFactory.cs) discovers that implicit conversion via reflection once per response type and caches a compiled delegate.

[ExceptionToProblemDetails](../src/BUTR.Site.NexusMods.Application/Shared/Services/ExceptionToProblemDetails.cs) maps a failed result's error to a `ProblemDetails` HTTP status code:

| Exception (in [Domain/Exceptions](../src/BUTR.Site.NexusMods.Domain/Exceptions)) | HTTP status |
| --- | --- |
| `NotFoundException` | 404 |
| `AccessDeniedException` | 403 |
| `InvalidInputException` | 400 |
| `FailureException` | 400 |
| `CriticalFailureException` | 500 |
| any other exception | 500 |

The HTTP response exposes the exception message only for a `DomainException`. `RegistrationRequiredException` also attaches a `registrationTicket` extension field to the problem details.

## Validation

[ValidationBehavior](../src/BUTR.Site.NexusMods.Application/Behaviors/ValidationBehavior.cs) resolves every `IValidator<TMessage>` from the DI container and runs them all. If any rule fails, it joins the error messages into a single `InvalidInputException` and returns a failed result without invoking the handler. Messages with no registered validators proceed straight to the handler.

Validators are FluentValidation `AbstractValidator<T>` classes placed alongside their command and registered with `[ScopedService<IValidator<TCommand>>]`. [FluentValidationRules.cs](../src/BUTR.Site.NexusMods.Application/Validation/FluentValidationRules.cs) provides shared rules such as `IsUri`, `IsValidName`, and `IsValidSteamOpenId`.

Configuration options use the same FluentValidation model. [OptionsValidationExtensions.AddValidatedOptions](../src/BUTR.Site.NexusMods.Application/Validation/OptionsValidationExtensions.cs) binds a configuration section, registers its validator, and enables `ValidateOnStart`, naming both the configuration key and matching environment variable in each error message. `Program.cs` calls `IStartupValidator.Validate()` before applying database migrations, stopping the host on invalid configuration before it touches the database. See [configuration.md](configuration.md) and [deployment.md](deployment.md) for the configuration sections.

## Service registration

### Registration attributes

The [DependencyInjection](../src/BUTR.Site.NexusMods.DependencyInjection) project defines marker attributes that implement `IToRegister`:

| Attribute | Generic forms | Generated call |
| --- | --- | --- |
| `[TransientService]` | 0 or 1 interface | `AddTransient` |
| `[ScopedService]` | 0, 1, 2, or 4 interfaces | `AddScoped` |
| `[SingletonService]` | 0, 1, or 2 interfaces | `AddSingleton` |
| `[HostedService]` | none | `AddHostedService` |

For example, `[ScopedService<IQueryDispatcher>]` on `QueryDispatcher` generates `services.AddScoped<IQueryDispatcher, QueryDispatcher>()`.

### The registration generator

[SourceGenerator.cs](../src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/SourceGenerator.cs) in `DependencyInjection.Analyzer` is an incremental source generator that runs in `Application`, `Server.Persistence`, and `Server`:

- Scans every non-abstract class decorated with an attribute implementing `IToRegister`.
- Emits `AutoGeneratedServicesRegistration.g.cs`, containing a `ServiceCollectionExtensions` class in a namespace matching the assembly name.
- Generates a single extension method named `ConfigureServices_<AssemblyName>` with dots replaced by underscores (for example, `ConfigureServices_BUTR_Site_NexusMods_Application`).
- When a class specifies two or more interfaces, registers the concrete class once and forwards each interface to that shared instance. Because instance forwarding is only valid for shared-instance lifetimes, `[TransientService]` accepts at most one interface.
- Sorts registrations by type name to keep generated output deterministic across builds.
- Reports diagnostic error `BUTRDI001` if an `IToRegister` attribute does not map to a recognized lifetime.

### Composition in Program.cs

[Program.cs](../src/BUTR.Site.NexusMods.Server/Program.cs) builds the DI container in this order:

1. Logging (Serilog) and OpenTelemetry export.
2. JSON options and 13 `AddValidatedOptions` calls, one per configuration section.
3. `AddPersistence()` from [Server.Persistence RegistrationExtensions](../src/BUTR.Site.NexusMods.Server.Persistence/RegistrationExtensions.cs), which calls `ConfigureServices_BUTR_Site_NexusMods_Server_Persistence()` and `AddEntityConfigurations()` and registers `BaseAppDbContext` along with the factories for `AppDbContextRead` and `AppDbContextWrite`.
4. `AddApplication()` from [Application Registrations.cs](../src/BUTR.Site.NexusMods.Application/Registrations.cs), which registers keyed services, Mediator, the two pipeline behaviors, the generated `ConfigureServices_BUTR_Site_NexusMods_Application()`, and the typed HTTP clients.
5. `ConfigureServices_BUTR_Site_NexusMods_Server()` for the host project's generated registrations.
6. Host services: data protection keys stored in `BaseAppDbContext`, health checks, authentication schemes, rate limiting, controllers, OpenAPI, the MCP server, and Quartz jobs.

After `Build()`, the host maps middleware and endpoints, validates options, runs `SeedDbContextAsync<BaseAppDbContext>()` (EF Core `MigrateAsync`), and starts serving requests.

Most typed HTTP clients in `AddApplication` share a single Polly retry policy using decorrelated jitter backoff with a 1-second median first delay and 5 retries. The webhook client is configured differently: it disables redirect following, and its connect callback blocks private network addresses via `PrivateNetworkGuard` unless `AllowInsecureWebhookUrls` is enabled.

## Source generators

| Generator | Runs in | Reads | Emits |
| --- | --- | --- | --- |
| `SourceGenerator` ([DependencyInjection.Analyzer](../src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/SourceGenerator.cs)) | Application, Server.Persistence, Server | Classes with an `IToRegister` attribute | `ConfigureServices_<AssemblyName>` extension method |
| `IdentityEqualityGenerator` ([Domain.SourceGenerator](../src/BUTR.Site.NexusMods.Domain.SourceGenerator/IdentityEqualityGenerator.cs)) | Domain | `partial` classes with `[IsIdentity]` members, including inherited members | `Equals`, `GetHashCode`, `==`, `!=`, and `IEquatable<T>` over those members |
| `ApplyEntityConfigurationsGenerator` ([Server.Persistence.SourceGenerator](../src/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator/ApplyEntityConfigurationsGenerator.cs)) | Server.Persistence | Classes that derive from `BaseEntityConfiguration<T>` or `BaseEntityConfigurationWithTenant<T>` | `AddEntityConfigurations()` and `ApplyEntityConfigurations(modelBuilder, factory)` |
| `WebJsonSerializableListGenerator` ([Server.SourceGenerator](../src/BUTR.Site.NexusMods.Server.SourceGenerator/WebJsonContextGenerator.cs)) | Server | Public controller actions with an HTTP method or route attribute | A commented list of `[JsonSerializable]` hints |

- **`IdentityEqualityGenerator`** gives entities value equality based on their identity keys. For instance, [ModEntity](../src/BUTR.Site.NexusMods.Domain/Entities/ModEntity.cs) marks `Id` with `[IsIdentity]` and its base class [TenantWithEvents](../src/BUTR.Site.NexusMods.Domain/TenantWithEvents.cs) marks `TenantId`, so two `ModEntity` instances compare equal when both keys match. The generator skips any type that already overrides `Equals` or `GetHashCode`, implements `IEquatable<T>`, or declares `operator ==`. Comparisons use `EqualityComparer<T>.Default` so members without an `==` operator work as expected.
- **`ApplyEntityConfigurationsGenerator`** eliminates runtime assembly scanning by registering each configuration class in DI under its closed base type. [BaseAppDbContext](../src/BUTR.Site.NexusMods.Server.Persistence/Repository/BaseAppDbContext.cs) invokes `ApplyEntityConfigurations` inside `OnModelCreating`, where `IEntityConfigurationFactory` resolves and applies each configuration. See [persistence.md](persistence.md) for details on the configuration classes.
- **`WebJsonSerializableListGenerator`** collects controller return payloads and `[FromBody]` parameter types, unwrapping `Task<T>`, `ActionResult<T>`, `ApiResult<T>`, and `ApiResultPaging<T>` (as `Paging<T>`). Rather than modifying the serializer context directly, it emits commented `[JsonSerializable]` attributes into `WebJsonSerializableHints.g.cs` for developers to copy into [WebJsonSerializerContext](../src/BUTR.Site.NexusMods.Server/WebJsonSerializerContext.cs). `Program.cs` places `WebJsonSerializerContext.Default` first and the Application [SerializerContext](../src/BUTR.Site.NexusMods.Application/Shared/SerializerContext.cs) second in the HTTP JSON type resolver chain.

## Multitenancy

The site assigns one tenant per game. [TenantId](../src/BUTR.Site.NexusMods.Domain.Primitives/TenantId.cs) is a Vogen value object backed by a `byte`:

| Value | Meaning |
| --- | --- |
| `TenantId.None` (0) | No tenant. Global work uses it, and it disables the tenant query filter. |
| `Bannerlord`, `Rimworld`, `StardewValley`, `Valheim`, `Terraria` | The five known tenants, listed in `TenantId.Values`. |
| `TenantId.Error` (255) | Sentinel used when the tenant could not be determined. Units of work refuse to start with it. |

`TenantId.PublicValues` contains only `Bannerlord`. [TenantAccessMiddleware](../src/BUTR.Site.NexusMods.Server/Tenant/TenantAccessMiddleware.cs) returns HTTP 403 for any non-public known tenant unless the caller holds a staff role in that tenant.

### Tenant on the request

[TenantMiddleware](../src/BUTR.Site.NexusMods.Server/Tenant/TenantMiddleware.cs) inspects two endpoint attributes, with action-level attributes taking precedence over controller-level ones:

- [TenantRequiredAttribute](../src/BUTR.Site.NexusMods.Server/Tenant/TenantRequiredAttribute.cs): requires the `Tenant` request header to contain the byte value of a known tenant, returning HTTP 400 with a `ProblemDetails` body otherwise.
- [TenantNoneAttribute](../src/BUTR.Site.NexusMods.Server/Tenant/TenantNoneAttribute.cs): sets the tenant to `TenantId.None`.

The middleware stores the resolved tenant in [TenantContextAccessor](../src/BUTR.Site.NexusMods.Server/Services/TenantContextAccessor.cs) (the implementation of `ITenantContextAccessor`), which holds the value in an `AsyncLocal`. Using `AsyncLocal` gives each execution context its own copy, preventing nested or concurrent scopes from clearing an outer context's tenant. If no value is set in the `AsyncLocal`, the accessor falls back to the `Tenant` header on the current `HttpContext`, returning `TenantId.Error` if that also fails.

### Tenant in data access

Tenant-scoped entities implement [ITenantEntity](../src/BUTR.Site.NexusMods.Domain/ITenantEntity.cs), typically by inheriting from `TenantWithEvents`. [UnitOfWorkFactory](../src/BUTR.Site.NexusMods.Server.Persistence/Repository/UnitOfWorkFactory.cs) initializes each new unit of work with the ambient tenant (or an explicit tenant passed by the caller) and throws `InvalidOperationException` if the ambient tenant is `TenantId.Error`. See [persistence.md](persistence.md#tenant-scoping) for how the global query filter works.

### Tenant in background jobs

[QuartzConfigurationExtensions](../src/BUTR.Site.NexusMods.Server/Extensions/QuartzConfigurationExtensions.cs) registers `AddJob<TJob>` once for each tenant in `TenantId.Values`, storing the tenant byte in the job key group so jobs can retrieve it with `context.GetTenant()`. `AddGlobalJob<TJob>` registers a single job under `TenantId.None` for tables without a tenant column. See [eventing-and-jobs.md](eventing-and-jobs.md) for the job schedule and list.

### Per-tenant capabilities

Game-specific services are registered as DI services keyed by `TenantId`. `AddApplication` registers:

| Service | Tenants |
| --- | --- |
| `ICrashReportDiagnosticService` | Bannerlord |

Callers resolve these with `serviceProvider.GetKeyedService<T>(tenant)` and skip the work early when null is returned. For example, [GetCrashReportDiagnosticsQueryHandler](../src/BUTR.Site.NexusMods.Application/CrashReport/Queries/GetCrashReportDiagnostics/GetCrashReportDiagnosticsQueryHandler.cs) returns empty diagnostics when no `ICrashReportDiagnosticService` is registered for the active tenant.

Mod file scanning uses an explicit mapping rather than a keyed service. [ManifestFormats.FromTenant](../src/BUTR.Site.NexusMods.Application/ModuleManifests/ManifestFormats.cs) maps a tenant to its `ManifestFormat` (Bannerlord, Rimworld, BepInEx for Valheim, Terraria, or StardewValley), or returns null if that tenant's mods are not parsed. The server includes that format with each parse request so [ModuleManifestParsers](../src/BUTR.Site.NexusMods.Parsing/ModuleManifests/ModuleManifestParsers.cs) in `Parsing` can instantiate the matching parser. When a tenant has no format, [NexusModsModProcessor](../src/BUTR.Site.NexusMods.Application/NexusModsMod/Services/NexusModsModProcessor.cs) returns `ModProcessResult.NotFound`.

The same keyed-service pattern is used for other domains: `IIntegrationService` and `IIntegrationHealthValidator` are keyed by `IntegrationType`, and `IModListingVerifier` is keyed by `ModProviderType`. Steam has no health validator because it stores no credentials, so the health sweep skips it.

## Application/Shared

[Application/Shared](../src/BUTR.Site.NexusMods.Application/Shared) contains code shared across multiple feature folders (while single-feature folders such as `Mod`, `CrashReport`, and `Discord` hold feature-specific code).

| Area | Contents |
| --- | --- |
| [Commands](../src/BUTR.Site.NexusMods.Application/Shared/Commands) | `OAuthLinkCommandHandlerBase` (linking Discord, GitHub, and GOG), `RemoveIntegrationCommandHandlerBase` (unlinking Discord, GitHub, GOG, and Steam), and `ValidateIntegrationsCommand`. |
| [Queries](../src/BUTR.Site.NexusMods.Application/Shared/Queries) | `IntegrationUserInfoQueryHandlerBase` for linked-account info queries across Discord, GitHub, and GOG. |
| [Services](../src/BUTR.Site.NexusMods.Application/Shared/Services) | `ICurrentUserService`, integration services and their resolver, integration health checks, `IExceptionToProblemDetails`, email sending and MJML templates, and `IDeliveryTrigger`. |
| [Events](../src/BUTR.Site.NexusMods.Application/Shared/Events) | `DeliveryQueuedEventHandler` (triggers an outbox delivery job after commit) and `IntegrationNotificationEventHandler` (queues user notifications when an integration is linked, removed, detached, or needs a new sign-in). |
| [Models](../src/BUTR.Site.NexusMods.Application/Shared/Models) and [Options](../src/BUTR.Site.NexusMods.Application/Shared/Options) | Integration configuration records, profile and role models, and `EmailOptions`. |
| [UserModAccess.cs](../src/BUTR.Site.NexusMods.Application/Shared/UserModAccess.cs) | Query builders over `IQueryContext` for the mods, listings, and modules visible to a user. |
| [OutboxDelivery.cs](../src/BUTR.Site.NexusMods.Application/Shared/OutboxDelivery.cs) | Retry backoff, attempt limits, and retention rules shared by outbox delivery commands. |
| [SerializerContext.cs](../src/BUTR.Site.NexusMods.Application/Shared/SerializerContext.cs) | `System.Text.Json` source-generated context for Application types. |
| Small helpers | `OrThrowExtensions`, `HmacSha256Signature`, and extensions for `IAsyncEnumerable`, `StringBuilder`, and `TextWriter`. |

The base handlers implement the shared workflow, while subclasses supply integration-specific steps. For example, `OAuthLinkCommandHandlerBase` handles account merge conflicts and persists the integration, while each subclass implements `ExchangeAndBuildAsync` to exchange the OAuth code and build the configuration.

`UserModAccess` accepts `IQueryContext` rather than `IUnitOfRead`, allowing callers to pass either a read unit or an open write unit.

## Related topics

These pages cover each area in depth:

- [domain.md](domain.md): entities, Vogen primitives in `Domain.Primitives`, and domain event types.
- [persistence.md](persistence.md): read and write units, DbContexts, the tenant query filter, two-phase event dispatch, and the outbox.
- [eventing-and-jobs.md](eventing-and-jobs.md): domain event handlers, Quartz jobs, and notifications.
- [server-api.md](server-api.md): the host pipeline, controllers, the OpenAPI document, and filter/sort query syntax.
- [authentication.md](authentication.md): authentication schemes, roles, and the `Authentication` project.
- [crash-reports.md](crash-reports.md): crash reports and the v13 and v14 parser projects.
- [mods-and-providers.md](mods-and-providers.md): mods, listings, and mod providers (Nexus Mods, Steam Workshop, and GitHub).
- [frontend.md](frontend.md): the React application in `src/frontend` and the generated API client.
- [development.md](development.md): tests, CI, and tooling.
- [configuration.md](configuration.md) and [deployment.md](deployment.md): configuration sections, the container image, and health probes.

## Directories with no tracked source

Six directories under `src/` contain no tracked files (`git ls-files` returns nothing for them) and are not referenced by any project in the solution: `BUTR.Site.NexusMods.Client`, `BUTR.Site.NexusMods.ServerClient`, `BUTR.Site.NexusMods.Shared`, `BUTR.Site.NexusMods.Server.ValueObjects.TVO`, `BUTR.Site.NexusMods.Server.ValueObjects.Vogen`, and `temp-open-api-client`. Local checkouts may still have leftover `obj/` build output inside them, which `.gitignore` excludes. The `BUTR.Site.NexusMods.Shared.Helpers` namespace still exists, but its source files live in [Domain.Primitives/Utils](../src/BUTR.Site.NexusMods.Domain.Primitives/Utils).
