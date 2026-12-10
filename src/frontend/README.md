# BUTR Site Frontend

Single-page web client for the BUTR Site backend (`src/BUTR.Site.NexusMods.Server`).

## Stack

- Vite 8, React 19, TypeScript 6
- TanStack Router (file-based routes), TanStack Query, TanStack Table
- Tailwind CSS 4 with a small token layer (`src/styles/`)
- React Aria Components for accessible primitives
- Orval generates a typed TanStack Query client from the server's OpenAPI document
- Vitest and Testing Library for unit tests, Playwright for end-to-end tests

## Develop

```bash
pnpm install
pnpm api:generate   # regenerate the API client from ../BUTR.Site.NexusMods.Server.json
pnpm dev            # http://localhost:5173
```

A build of the server project (`dotnet build src/BUTR.Site.NexusMods.Server`) writes the OpenAPI
document. When the document changes, run `pnpm api:generate` again. Git ignores the generated
client under `src/api/generated/` and the route tree `src/routeTree.gen.ts`.

Environment variables (see `.env.local` for a local override):

| Variable                | Purpose                                                        |
| ----------------------- | -------------------------------------------------------------- |
| `VITE_BACKEND_ENDPOINT` | Backend base URL. Defaults to the production backend.          |
| `VITE_BASE`             | Public sub-path the app is served from. Defaults to `/`.       |
| `VITE_ENABLE_DEMO`      | `true` offers demo mode in a production build. Off by default. |

## Demo mode

The login screen offers a demo session that needs no backend. The demo is available under
`pnpm dev` and in production builds made with `VITE_ENABLE_DEMO=true`. Other builds hide it and
drop any stored demo session.

An in-memory resolver (`src/api/demo/`) answers the requests of the API client with deterministic
seed data, so you can use every screen offline. You can start a demo session at any staff role to
reach the role-gated screens. The Playwright suite runs against demo mode.

## Browser-side tools

The localization tools (string parser, localizer, assembly string editor) run in the browser on a
.NET WebAssembly bundle from `src/BUTR.Site.NexusMods.WasmTools`. The repository holds the
published runtime under `wasm/`. Vite bundles it into the web worker (`src/lib/wasm/`) as a single
chunk. The browser loads that chunk only when you open a localization tool. To refresh the runtime:

```bash
cd src/BUTR.Site.NexusMods.WasmTools   # its global.json pins the SDK band that carries the wasm-tools workload
dotnet workload install wasm-tools
dotnet publish -c Release
# replace src/frontend/wasm/ with the files in bin/Release/net11.0/publish/wwwroot/_framework/
```

## Checks

```bash
pnpm typecheck      # tsc
pnpm lint           # eslint
pnpm format:check   # prettier
pnpm test           # vitest
pnpm e2e            # playwright, starts its own dev server
pnpm build          # production build to dist/
```

See [CONVENTIONS.md](./CONVENTIONS.md) for code organisation and style, and
[docs/frontend.md](../../docs/frontend.md) for a map of the source, the data flow and the build.
