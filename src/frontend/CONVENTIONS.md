# Frontend conventions

## Layout

```text
src/
  api/          HTTP layer: Orval mutator (http.ts), response adapters, demo-mode resolver
  api/generated Orval output (not committed; run `pnpm api:generate`)
  components/   Reusable UI kit (components/app) and charts
  features/     One folder per screen or feature: screen component, api.ts hooks, logic, tests
  lib/          Cross-cutting utilities: auth, tenant, theme, settings, wasm sidecar
  routes/       TanStack Router file routes; each route file only wires a feature screen
  styles/       Tailwind entry point, design tokens, badge tints
```

A feature folder owns its data hooks (`api.ts`), pure helpers (`logic.ts`), types and tests.
Route files stay thin: they declare search params and render the feature screen.

## Data access

- Call the generated hooks from `src/api/generated/<tag>/` inside a feature `api.ts`, unwrap the
  `{ value, error }` envelope with `unwrap` from `src/api/http.ts`, and adapt wire models to view
  models there. Screens never import generated code directly.
- Server-side filtering, sorting and paging use the backend's Sieve-style grammar. Filter and sort
  names are the PascalCase property names of the backend model.
- Query parameters that should be absent must be `undefined`, not `null`; the generated client
  serialises `null` as the literal string `"null"`.
- Demo mode routes every request through `src/api/demo/`. When adding an endpoint, add a matching
  branch to the demo resolver so the offline path keeps working.
- Reset per-tenant screen state with the adjust-state-during-render pattern (compare the tenant id
  against a stored copy and reset during render), not with `useEffect`.

## Components

Shared building blocks live in `src/components/app/`: `Button`, `Card`, `TextInput`, `Badge`
variants, `SegmentedControl`, `StatTile`, `FilterPill`, `SearchSuggest`, `DateRangeMenu`,
`DataGrid`, `Pager`, `Dropdown`, `DropZone`, `PageHeader`, `useToast`, and `charts/`. Badge
colours are keyed through `badgeTokens.ts` so they follow the theme.

## Styling

Tailwind 4 with token utilities defined in `src/styles/index.css`: `bg-sf`, `bg-bg`,
`text-tx1` to `text-tx5`, `border-bd1`/`bd2`/`bd3`, `bg-goldbg`, `text-gold-tx`,
`rounded-card`/`input`/`pill`, `font-mono`. Use tokens rather than hex values so light and dark
themes (toggled by `.butr-dark` on `<html>`) both work. The sidebar is a constant dark surface.

## Comments

Comment the intent or the constraint, not the mechanics. Notes that record a coupling to the
backend (enum casing on the wire, header names, filter grammar, files to keep in sync) are the
most useful comments in this codebase; keep them short and present-tense.

## Checks before opening a pull request

```bash
pnpm typecheck && pnpm lint && pnpm format:check && pnpm test
```

Add a unit test for any pure filtering or transform helper (see `features/crashReports/logic.test.ts`).
