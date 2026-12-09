# Documentation

BUTR.Site.NexusMods is a multitenant platform for game modding, built with an ASP.NET Core backend (`src/`), a React web client (`src/frontend`), and PostgreSQL. Each supported game runs as its own tenant; Mount & Blade II: Bannerlord is currently the only public tenant, while other tenants are restricted to staff.

## Where to start

| Goal | Document |
| --- | --- |
| Learn what each project does | [PROJECTS.md](PROJECTS.md) |
| Understand the architecture and request flow | [architecture.md](architecture.md) |
| Set up a local environment, build, test, and contribute | [development.md](development.md) |
| Deploy and configure the server in production | [deployment.md](deployment.md) and [configuration.md](configuration.md) |

## Backend

| Document | Contents |
| --- | --- |
| [architecture.md](architecture.md) | Layers, project dependencies, mediator dispatch and behaviors, service registration, source generators, and multitenancy |
| [domain.md](domain.md) | Entities, domain events, enums, result types, and Vogen value objects |
| [persistence.md](persistence.md) | EF Core setup, entity configurations, migrations, and repositories |
| [server-api.md](server-api.md) | Startup and middleware pipeline, controllers, API results, OpenAPI, JSON contexts, and the filter/sort grammar |
| [authentication.md](authentication.md) | Sign-in flows, tokens, roles, linked accounts, and Discord linked roles |
| [eventing-and-jobs.md](eventing-and-jobs.md) | Domain event dispatch, Quartz jobs, background services, notifications, and webhooks |

## Features

| Document | Contents |
| --- | --- |
| [crash-reports.md](crash-reports.md) | Crash report ingestion, storage, search and grouping, fingerprints, statistics, and autocomplete |
| [mods-and-providers.md](mods-and-providers.md) | Mods, Nexus Mods, Steam Workshop, GOG, module manifests, and enabling new tenants |

## Web client

| Document | Contents |
| --- | --- |
| [frontend.md](frontend.md) | Tech stack, directory layout, data flow, demo mode, tests, and WasmTools |
| [frontend README](../src/frontend/README.md) | Quick start for the web client |
| [frontend conventions](../src/frontend/CONVENTIONS.md) | Coding conventions for the web client |

## Operations

| Document | Contents |
| --- | --- |
| [deployment.md](deployment.md) | Required settings, container images, and how to run them |
| [configuration.md](configuration.md) | Optional settings for OpenTelemetry, CORS, the parsing service, and trusted proxies |
| [development.md](development.md) | Local setup, build system, migrations, tests, the live-test stack, and CI workflows |
