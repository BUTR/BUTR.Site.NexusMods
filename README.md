# BUTR.Site.NexusMods

A multitenant service for game modding, with an ASP.NET Core backend, a React web client and a PostgreSQL database.
It collects crash reports from players and shows mod authors the crashes that involve their mods.

## Features

Most screens need a sign-in. A user signs in with Nexus Mods single sign-on, a Nexus Mods API key or Steam.

- Crash reports: shows the crash reports that involve your mods. The default view groups reports by fingerprint,
  so one row is one distinct crash. A list view shows one row per report. You can filter, set a triage status and save
  your own views.
- Mods: lists your mods. One mod can have listings on Nexus Mods, Steam Workshop and GitHub. You can link, import,
  rename, merge and split mods. The server checks that you own a listing through your linked account.
- Statistics:
  - Exception types: the distribution of exception types for the active game.
  - Involved mods: the stability of a mod across game versions and mod versions.
  - Nexus Mods activity: downloads and page views of one Nexus Mods mod against its crash reports.
- Exposed mods: lists the module ids that the server found when it scanned mod files on each provider.
- Distributed by others: lists mods by other authors that distribute a module id you also use.
- Localization tools: three tools that run in the browser on a .NET WebAssembly module. They need no sign-in, and
  your file stays on your machine.
  - String parser: reads the translation strings from a mod .dll file and exports them as CSV.
  - Localizer: reads the same strings, lets you translate them and exports an XML file for the game.
  - Assembly string editor: finds hardcoded strings that the game cannot translate, lets you edit them and exports the
    changed assembly.
- Linked accounts: link Discord, GitHub, Steam and GOG accounts to your profile. Discord linked roles use these
  links.
- Notifications and webhooks: get notifications by email or Discord. Subscribe a webhook to site events.
- API access: create API keys, read the API reference in the client, or connect a tool to the MCP endpoint.
- Staff tools: link manager, role manager and a manager for the background jobs.

## Repository layout

| Path | Content |
| --- | --- |
| `src/` | The backend solution `BUTR.Site.NexusMods.sln`. See [docs/PROJECTS.md](docs/PROJECTS.md) for a project map. |
| [`src/frontend`](src/frontend/README.md) | The web client. |
| `docs/` | Documentation. Start at [docs/README.md](docs/README.md). |
| `build/` | Shared MSBuild properties. |
| `.github/workflows/` | The backend image build, the frontend deploy and the daily format check. |

## Documentation

| You want to | Read |
| --- | --- |
| Set up a machine, build and test | [docs/development.md](docs/development.md) |
| Understand the layers and the path of a request | [docs/architecture.md](docs/architecture.md) |
| Run the server in production | [docs/deployment.md](docs/deployment.md) and [docs/configuration.md](docs/configuration.md) |
| Work on the web client | [src/frontend/README.md](src/frontend/README.md) and [docs/frontend.md](docs/frontend.md) |
| Find any other topic | [docs/README.md](docs/README.md) |

## License

See [LICENSE](LICENSE).
