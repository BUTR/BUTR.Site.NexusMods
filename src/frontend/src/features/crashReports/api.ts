import { useCallback, useMemo } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useCrashReportsPaginated,
  useCrashReportsGrouped,
  useCrashReportsStats,
  useCrashReportsViews,
  useCrashReportsUpdate,
  useCrashReportsGroupResolve,
  useCrashReportsSaveView,
  useCrashReportsDeleteView,
} from '@/api/generated/crash-reports/crash-reports';
import {
  useAutocompleteExceptionTypes,
  useAutocompleteGameVersions,
  useAutocompleteModNames,
  useAutocompleteModuleIds,
  useAutocompleteModuleVersions,
} from '@/api/generated/autocomplete/autocomplete';
import type { ModNameSuggestionModel } from '@/api/generated/model/modNameSuggestionModel';
import type { PagingOfUserCrashReportModel } from '@/api/generated/model/pagingOfUserCrashReportModel';
import type { PagingOfCrashReportGroupModel } from '@/api/generated/model/pagingOfCrashReportGroupModel';
import type { CrashReportStatsModel } from '@/api/generated/model/crashReportStatsModel';
import type { CrashReportSavedViewModel } from '@/api/generated/model/crashReportSavedViewModel';
import type { CrashReportStatus } from '@/api/generated/model/crashReportStatus';
import type { CrashReportFingerprintStatus } from '@/api/generated/model/crashReportFingerprintStatus';
import { unwrap } from '@/api/http';
import { useDebounced } from '@/lib/useDebounced';
import {
  adaptCrashRow,
  formatUtc,
  fpStatusFromDisplay,
  fpStatusToDisplay,
  pagerFromMetadata,
  sieveFilters,
  statusFromDisplay,
  type SieveFilter,
} from '@/api/adapters';
import type { Suggestion } from '@/components/app/SearchSuggest';
import { dateFilterBounds, daysAgoCutoffIso, type DateFilter } from '@/components/app/dateRange';
import {
  EMPTY_FILTERS,
  migrateModuleFilter,
  parseModuleQuery,
  savedViewMode,
  type CrashFilters,
  type BuiltinView,
  type CustomView,
  type ViewMode,
} from './logic';
import type { CrashReportRow, CrashReportGroup } from './types';

// Filtering and paging are server-side via the Sieve grammar; on arrays `@=` is exact element
// containment.

// Both ends of a date filter are optional; a preset or a half-open range bounds one side only.
function dateTerms(column: string, date: DateFilter | null): SieveFilter[] {
  if (!date) return [];
  const bounds = dateFilterBounds(date);
  return [
    ...(bounds.from ? [{ name: column, op: '>=' as const, value: bounds.from }] : []),
    ...(bounds.to ? [{ name: column, op: '<=' as const, value: bounds.to }] : []),
  ];
}

export function buildCrashSieve(
  filters: CrashFilters,
  view: BuiltinView,
  search: string,
): string | null {
  const terms: SieveFilter[] = [];
  // One `Module` term covers both forms: "id@version" pins a version, a bare "id" matches any.
  if (filters.module) terms.push({ name: 'Module', op: '@=', value: filters.module });
  if (filters.game) terms.push({ name: 'GameVersion', op: '==', value: filters.game });
  // Exact match on the indexed column, not a substring scan of the exception body.
  if (filters.exceptionType)
    terms.push({ name: 'ExceptionType', op: '==', value: filters.exceptionType });
  if (filters.fp) terms.push({ name: 'Fingerprint', op: '==', value: filters.fp });
  if (filters.mod) terms.push({ name: 'ModPairs', op: '@=', value: filters.mod });
  if (filters.fps)
    terms.push({ name: 'FingerprintStatus', op: '==', value: fpStatusFromDisplay(filters.fps) });
  terms.push(...dateTerms('CreatedAt', filters.date));

  // An explicit date replaces the view's recency; two lower bounds on CreatedAt would narrow to the
  // later one.
  const recency = filters.date ? 'none' : view;
  if (view === 'all-new') terms.push({ name: 'Status', op: '==', value: 'New' });
  if (recency === 'recent') terms.push({ name: 'CreatedAt', op: '>=', value: daysAgoCutoffIso(7) });
  else if (recency === 'recent30')
    terms.push({ name: 'CreatedAt', op: '>=', value: daysAgoCutoffIso(30) });

  const q = search.trim();
  if (q) terms.push({ name: 'Exception', op: '@=*', value: q });

  return sieveFilters(terms);
}

// Every term here must also be in the backend's `WindowTotalTranslationTests.SupportedFilters`;
// the paging total is a window function; a filter EF wraps in an outer SELECT under-reports it.
export function buildGroupedSieve(filters: CrashFilters, view: BuiltinView): string | null {
  const terms: SieveFilter[] = [];
  // An explicit date replaces the view's recency, matching buildCrashSieve.
  if (filters.date) terms.push(...dateTerms('Latest', filters.date));
  else if (view === 'recent') terms.push({ name: 'Latest', op: '>=', value: daysAgoCutoffIso(7) });
  else if (view === 'recent30')
    terms.push({ name: 'Latest', op: '>=', value: daysAgoCutoffIso(30) });
  if (filters.fps)
    terms.push({ name: 'Status', op: '==', value: fpStatusFromDisplay(filters.fps) });
  if (filters.exceptionType)
    terms.push({ name: 'ExceptionType', op: '==', value: filters.exceptionType });
  if (filters.fp) terms.push({ name: 'Fingerprint', op: '==', value: filters.fp });
  // Both resolved against the rollup's arrays before the projection, as the list does with its own.
  if (filters.module) terms.push({ name: 'Module', op: '@=', value: filters.module });
  if (filters.game) terms.push({ name: 'GameVersion', op: '==', value: filters.game });
  return sieveFilters(terms);
}

// Sieve `sorts` value: the backend model property name, with a `-` prefix for descending.
function sortParam(sort: { key: string; desc: boolean }): string {
  return `${sort.desc ? '-' : ''}${sort.key}`;
}

export function useCrashRows(args: {
  enabled: boolean;
  filters: CrashFilters;
  view: BuiltinView;
  search: string;
  page: number;
  pageSize: number;
  sort: { key: string; desc: boolean };
}) {
  const query = useCrashReportsPaginated(
    {
      filters: buildCrashSieve(args.filters, args.view, args.search),
      sorts: sortParam(args.sort),
      page: args.page,
      'page-size': args.pageSize,
    },
    { query: { enabled: args.enabled, placeholderData: (prev) => prev } },
  );

  // adaptCrashRow parses and formats every row, and a fresh `rows` array makes TanStack rebuild its
  // row model, so both are memoised on the cached response.
  const paging = useMemo(
    () => (query.data ? unwrap<PagingOfUserCrashReportModel | null>(query.data) : null),
    [query.data],
  );
  const rows = useMemo<CrashReportRow[]>(() => (paging?.items ?? []).map(adaptCrashRow), [paging]);
  const pager = useMemo(() => pagerFromMetadata(paging?.metadata), [paging]);

  return { query, rows, pager };
}

export function useCrashGroups(args: {
  enabled: boolean;
  filters: CrashFilters;
  view: BuiltinView;
  page: number;
  pageSize: number;
  sort: { key: string; desc: boolean };
}) {
  const query = useCrashReportsGrouped(
    {
      filters: buildGroupedSieve(args.filters, args.view),
      sorts: sortParam(args.sort),
      page: args.page,
      'page-size': args.pageSize,
    },
    { query: { enabled: args.enabled, placeholderData: (prev) => prev } },
  );

  const paging = useMemo(
    () => (query.data ? unwrap<PagingOfCrashReportGroupModel | null>(query.data) : null),
    [query.data],
  );
  const groups = useMemo<CrashReportGroup[]>(
    () =>
      (paging?.items ?? []).map((g) => ({
        fp: g.fingerprint,
        exception: g.exceptionType,
        module: g.topModule,
        moduleVersion: g.topModuleVersion,
        games: g.gameVersions,
        count: Number(g.count),
        latest: formatUtc(g.latest),
        status: fpStatusToDisplay(g.status),
      })),
    [paging],
  );
  const pager = useMemo(() => pagerFromMetadata(paging?.metadata), [paging]);

  return { query, groups, pager };
}

export function useCrashStats() {
  const query = useCrashReportsStats();
  const value = query.data ? unwrap<CrashReportStatsModel | null>(query.data) : null;
  return {
    newThisWeek: Number(value?.newThisWeek ?? 0),
    awaitingTriage: Number(value?.awaitingTriage ?? 0),
    fixed30d: Number(value?.fixed30d ?? 0),
  };
}

/** Stable across renders, so callers can put it in dependency arrays. */
export function useInvalidateCrashReports() {
  const queryClient = useQueryClient();
  return useCallback(
    () =>
      queryClient.invalidateQueries({
        predicate: (q) => String(q.queryKey[0]).startsWith('/api/v1/crash-reports'),
      }),
    [queryClient],
  );
}

// Depends on the stable `mutate` functions rather than the per-render mutation result objects, so
// the grid's column defs that depend on this do not rebuild on every keystroke.
export function useCrashStatusMutations() {
  const invalidate = useInvalidateCrashReports();
  const { mutate: resolveMutate } = useCrashReportsGroupResolve();

  return useMemo(
    () => ({
      /** Set the shared group-level status of a fingerprint. `status` is a display string. */
      resolveGroup: (fp: string, status: string, onDone?: () => void) =>
        resolveMutate(
          {
            data: {
              fingerprint: fp,
              status: fpStatusFromDisplay(status) as CrashReportFingerprintStatus,
              comment: null,
            },
          },
          { onSuccess: () => (invalidate(), onDone?.()) },
        ),
    }),
    [resolveMutate, invalidate],
  );
}

/**
 * The peek panel's save: its state drives the button, so a failure is shown there rather than as a
 * toast, and an offline save reads as queued, not saved.
 */
export function useCrashReportUpdate() {
  const invalidate = useInvalidateCrashReports();
  const mutation = useCrashReportsUpdate({ mutation: { meta: { errorToast: false } } });
  const { mutate } = mutation;
  const save = useCallback(
    (id: string, status: string, comment: string) =>
      mutate(
        {
          data: {
            crashReportId: id,
            status: statusFromDisplay(status) as CrashReportStatus,
            comment,
          },
        },
        { onSuccess: () => void invalidate() },
      ),
    [mutate, invalidate],
  );
  return {
    save,
    reset: mutation.reset,
    /** Report id of the save these flags describe. */
    savingId: mutation.variables?.data.crashReportId ?? null,
    isPending: mutation.isPending && !mutation.isPaused,
    isPaused: mutation.isPaused,
    isSuccess: mutation.isSuccess,
    error: mutation.isError ? mutation.error : null,
  };
}

// Stored server-side as an opaque string: the JSON serialization of this shape. `mode` is absent
// from views saved before it was recorded.
export interface ViewPayload {
  filters: CrashFilters;
  search: string;
  view: BuiltinView;
  mode?: ViewMode;
}

export type ParsedViewPayload = Omit<CustomView, 'id' | 'name'>;

export function parseViewPayload(payload: string): ParsedViewPayload | null {
  try {
    const parsed = JSON.parse(payload) as Partial<ViewPayload> & {
      filters?: Partial<CrashFilters> & { mv?: string | null };
    };
    if (!parsed || typeof parsed !== 'object') return null;
    // `mv` is deleted rather than overridden so it cannot survive the spread, re-serialize through
    // saveCurrentView and be folded a second time into `id@v@v`.
    const rawFilters: Partial<CrashFilters> & { mv?: string | null } = { ...parsed.filters };
    delete rawFilters.mv;
    // Spread over EMPTY_FILTERS: older payloads may lack newer filter fields.
    const filters: CrashFilters = {
      ...EMPTY_FILTERS,
      ...rawFilters,
      ...(parsed.filters ? migrateModuleFilter(parsed.filters) : {}),
    };
    const view = parsed.view ?? 'none';
    return {
      filters,
      search: parsed.search ?? '',
      view,
      mode: savedViewMode({ mode: parsed.mode, view, filters }),
    };
  } catch {
    return null;
  }
}

export function useSavedViews() {
  const invalidate = useInvalidateCrashReports();
  const query = useCrashReportsViews();
  const save = useCrashReportsSaveView();
  const remove = useCrashReportsDeleteView();

  // Memoised so parseViewPayload's JSON.parse doesn't re-run for every saved view on every render.
  const views = useMemo<CustomView[]>(() => {
    const value = query.data ? unwrap<CrashReportSavedViewModel[] | null>(query.data) : null;
    return (value ?? []).flatMap((v) => {
      const payload = parseViewPayload(v.payload);
      return payload ? [{ id: v.viewId, name: v.name, ...payload }] : [];
    });
  }, [query.data]);

  return {
    views,
    saving: save.isPending,
    saveView: (name: string, payload: ViewPayload, onDone?: () => void) =>
      save.mutate(
        { data: { viewId: null, name, payload: JSON.stringify(payload) } },
        { onSuccess: () => (invalidate(), onDone?.()) },
      ),
    deleteView: (viewId: string, onDone?: () => void) =>
      remove.mutate({ viewId }, { onSuccess: () => (invalidate(), onDone?.()) }),
  };
}

// Wire enum casing varies by endpoint (int, camelCase, PascalCase); matching is case-insensitive.
const PROVIDER_LABELS: Record<string, string> = {
  '1': 'Nexus Mods',
  '2': 'Steam',
  '3': 'GitHub',
  nexusmodsmod: 'Nexus Mods',
  steamworkshopitem: 'Steam',
  githubrepository: 'GitHub',
};
const providerLabel = (p: unknown) => PROVIDER_LABELS[String(p).toLowerCase()] ?? String(p);

// Higher than the other suggestion kinds: a popular module has dozens of versions worth listing.
const PAIR_SUGGESTION_LIMIT = 25;

/**
 * Search-box suggestions. A `@` in the query switches to pair mode: text before it looks up module
 * ids, text after it looks up versions of the resolved module; other lookups are skipped.
 */
export function useCrashSuggestions(
  search: string,
  activeModule: string | null,
  apply: {
    module: (v: string) => void;
    mod: (pair: string, name: string) => void;
    game: (v: string) => void;
    exceptionType: (v: string) => void;
  },
): { suggestions: Suggestion[]; hint: string; emptyLabel: string; loading: boolean } {
  // Debounced: typing fires the lookups at most every 300ms, not per keystroke.
  const q = useDebounced(search.trim());

  const { pairMode, modulePart, versionPart } = parseModuleQuery(q);
  // Only a bare id can take a version; a filter that already pins one has nothing to add.
  const pinnable = activeModule && !activeModule.includes('@') ? activeModule : null;

  const enabled = modulePart.length >= 2;

  // Without `placeholderData` a new query key starts empty and the dropdown flashes its empty state
  // between keystrokes.
  const moduleQuery = useAutocompleteModuleIds(
    { 'module-id': modulePart },
    { query: { enabled, placeholderData: (prev) => prev } },
  );
  const modules = useMemo(
    () => (moduleQuery.data ? (unwrap<string[] | null>(moduleQuery.data) ?? []) : []),
    [moduleQuery.data],
  );

  // Generated query keys are [url, params]; the module id of a cached version list is read from it.
  const moduleIdOfVersionsKey = (key: readonly unknown[] | undefined): string | null => {
    const params = key?.[1] as { 'module-id'?: string | null } | undefined;
    return params?.['module-id'] ?? null;
  };

  // An exactly typed id wins; otherwise the first match. The server returns ids in ascending order,
  // so the shortest (e.g. `Bannerlord.ButterLib` over `Bannerlord.ButterLib.HotKeys`) sorts first.
  const targetModule = pairMode
    ? (modules.find((m) => m.toLowerCase() === modulePart.toLowerCase()) ?? modules[0] ?? null)
    : pinnable;
  const versionSearch = pairMode ? versionPart : q;
  const versionsEnabled = pairMode
    ? targetModule !== null
    : versionSearch.length >= 2 && enabled && pinnable !== null;

  const versionQuery = useAutocompleteModuleVersions(
    // Scoped to the module, so every suggestion is a pair that occurs in a real report.
    { 'module-version': versionSearch, 'module-id': targetModule },
    {
      query: {
        enabled: versionsEnabled,
        // Held over only while the module is unchanged, so a module switch never shows the previous
        // module's versions under the new id.
        placeholderData: (prev, prevQuery) =>
          moduleIdOfVersionsKey(prevQuery?.queryKey) === targetModule ? prev : undefined,
      },
    },
  );
  const modQuery = useAutocompleteModNames(
    { 'mod-name': q },
    { query: { enabled: enabled && !pairMode, placeholderData: (prev) => prev } },
  );
  const exceptionQuery = useAutocompleteExceptionTypes(
    { 'exception-type': q },
    { query: { enabled: enabled && !pairMode, placeholderData: (prev) => prev } },
  );
  const gameQuery = useAutocompleteGameVersions(
    { 'game-version': q },
    { query: { enabled: enabled && !pairMode, placeholderData: (prev) => prev } },
  );

  const hint = pairMode
    ? 'Pinning a version — Enter applies, ↑↓ completes into the box.'
    : '↑↓ completes a module into the box; add @version to pin one build (Bannerlord.Harmony@v2.4.2).';

  const suggestions = useMemo<Suggestion[]>(() => {
    if (!enabled) return [];
    const versions =
      versionsEnabled && versionQuery.data
        ? (unwrap<string[] | null>(versionQuery.data) ?? [])
        : [];
    const mods = modQuery.data
      ? (unwrap<ModNameSuggestionModel[] | null>(modQuery.data) ?? [])
      : [];
    const exceptions = exceptionQuery.data
      ? (unwrap<string[] | null>(exceptionQuery.data) ?? [])
      : [];
    const games = gameQuery.data ? (unwrap<string[] | null>(gameQuery.data) ?? []) : [];

    if (pairMode) {
      const pairs: Suggestion[] = targetModule
        ? versions.slice(0, PAIR_SUGGESTION_LIMIT).map((v) => ({
            kind: 'Module @ version',
            label: `${targetModule}@${v}`,
            completion: `${targetModule}@${v}`,
            onSelect: () => apply.module(`${targetModule}@${v}`),
          }))
        : [];

      // Lets the user correct a substring-matched resolution: picking one switches the target
      // module instead of applying it unpinned.
      const alternatives: Suggestion[] = modules
        .filter((m) => m !== targetModule)
        .map((m) => ({
          kind: 'Module',
          label: m,
          note: 'switch module',
          completion: `${m}@`,
          refine: `${m}@`,
        }));

      return [...pairs, ...alternatives];
    }

    return [
      ...modules.map((m) => ({
        kind: 'Module',
        label: m,
        completion: m,
        onSelect: () => apply.module(m),
      })),
      ...versions.map((v) => ({
        kind: 'Module @ version',
        label: `${pinnable}@${v}`,
        completion: `${pinnable}@${v}`,
        onSelect: () => apply.module(`${pinnable}@${v}`),
      })),
      ...mods.map((m) => ({
        kind: 'Mod',
        label: `${m.name} (${providerLabel(m.provider)})`,
        onSelect: () => apply.mod(m.modPair, m.name),
      })),
      ...games.map((g) => ({
        kind: 'Game',
        label: g,
        completion: g,
        onSelect: () => apply.game(g),
      })),
      ...exceptions.map((e) => ({
        kind: 'Exception',
        label: e,
        completion: e,
        onSelect: () => apply.exceptionType(e),
      })),
    ].slice(0, 12);
    // `apply` changes every render but closes over stable setters, so it is left out of the deps.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [
    enabled,
    pairMode,
    pinnable,
    targetModule,
    modules,
    versionsEnabled,
    versionQuery.data,
    modQuery.data,
    exceptionQuery.data,
    gameQuery.data,
  ]);

  // In pair mode the text is a module filter being built, so Enter does not search free text.
  const emptyLabel = pairMode
    ? `No recorded versions${targetModule ? ` for ${targetModule}` : ''} match that.`
    : 'No matches — Enter searches free text.';

  // Until the debounce settles and the lookups answer, an empty list does not mean "no matches".
  const typed = search.trim();
  const loading =
    typed.length >= 2 &&
    (typed !== q ||
      moduleQuery.isFetching ||
      versionQuery.isFetching ||
      modQuery.isFetching ||
      exceptionQuery.isFetching ||
      gameQuery.isFetching);

  return { suggestions, hint, emptyLabel, loading };
}
