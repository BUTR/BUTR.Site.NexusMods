import { describe, it, expect, vi } from 'vitest';
import { renderHook } from '@testing-library/react';

// The debounce defers the request, not the per-keystroke re-render; these tests pin the memoisation
// that keeps TanStack's row model from being rebuilt on every keystroke.

const PAGING = {
  items: [
    {
      id: 'a1',
      url: 'https://report.butr.link/AAAA.html',
      version: 13,
      runtime: '.NET 9',
      fingerprint: 'FP1',
      exceptionType: 'NullReferenceException',
      exception: 'boom',
      topModule: 'Bannerlord.Harmony',
      involvedModuleIds: ['Bannerlord.Harmony'],
      moduleIdToVersion: [{ moduleId: 'Bannerlord.Harmony', version: 'v2.4.2' }],
      gameVersion: 'v1.2.9',
      createdAt: '2026-07-01T00:00:00Z',
      status: 'New',
      fingerprintStatus: 'Unresolved',
      comment: '',
      fixedIn: null,
    },
  ],
  metadata: { currentPage: 1, totalPages: 3, totalCount: 120 },
};

// Includes every field CrashReportGroupModel guarantees (topModuleVersion, gameVersions), so a
// mapping that dereferences them is exercised here rather than only in the browser.
const GROUPED = {
  items: [
    {
      fingerprint: 'FP1',
      exceptionType: 'NullReferenceException',
      topModule: 'Bannerlord.Harmony',
      topModuleVersion: 'v2.4.2',
      gameVersions: ['v1.2.9', 'v1.2.12'],
      count: 7,
      latest: '2026-07-01T00:00:00Z',
      status: 'Unresolved',
    },
  ],
  metadata: { currentPage: 1, totalPages: 1, totalCount: 1 },
};

// One frozen response object per endpoint, as react-query hands back from cache between re-renders.
const LIST_RESPONSE = { data: { value: PAGING } };
const GROUPED_RESPONSE = { data: { value: GROUPED } };
const VIEWS_RESPONSE = {
  data: {
    value: [
      {
        viewId: 'v1',
        name: 'Saved',
        // Legacy payload with a standalone mv, so the migration path is exercised too.
        payload: JSON.stringify({
          filters: { module: 'Bannerlord.Harmony', mv: 'v2.4.2' },
          search: '',
          view: 'none',
        }),
      },
    ],
  },
};

// `mutate` is hoisted because React Query keeps it stable across renders while recreating the
// surrounding result object; production code depends on `mutate` for the same reason.
const UPDATE_MUTATE = vi.fn();
const RESOLVE_MUTATE = vi.fn();
const SAVE_MUTATE = vi.fn();
const DELETE_MUTATE = vi.fn();

vi.mock('@/api/generated/crash-reports/crash-reports', () => ({
  useCrashReportsPaginated: () => ({ data: LIST_RESPONSE, isLoading: false }),
  useCrashReportsGrouped: () => ({ data: GROUPED_RESPONSE, isLoading: false }),
  useCrashReportsStats: () => ({ data: undefined, isLoading: false }),
  useCrashReportsViews: () => ({ data: VIEWS_RESPONSE, isLoading: false }),
  // New result object each call with a stable `mutate`, mirroring React Query.
  useCrashReportsUpdate: () => ({ mutate: UPDATE_MUTATE, isPending: false }),
  useCrashReportsGroupResolve: () => ({ mutate: RESOLVE_MUTATE, isPending: false }),
  useCrashReportsSaveView: () => ({ mutate: SAVE_MUTATE, isPending: false }),
  useCrashReportsDeleteView: () => ({ mutate: DELETE_MUTATE, isPending: false }),
}));

vi.mock('@/api/generated/autocomplete/autocomplete', () => ({
  useAutocompleteExceptionTypes: () => ({ data: undefined }),
  useAutocompleteModNames: () => ({ data: undefined }),
  useAutocompleteModuleIds: () => ({ data: undefined }),
  useAutocompleteModuleVersions: () => ({ data: undefined }),
}));

// One client instance, as the real provider hands back from context; a fresh object per call would
// make the useCallback look unstable for reasons absent in the app.
const QUERY_CLIENT = { invalidateQueries: vi.fn() };
vi.mock('@tanstack/react-query', () => ({
  useQueryClient: () => QUERY_CLIENT,
}));

const {
  useCrashRows,
  useCrashGroups,
  useSavedViews,
  useCrashStatusMutations,
  useInvalidateCrashReports,
} = await import('./api');
const { EMPTY_FILTERS } = await import('./logic');

// Derived from EMPTY_FILTERS, so adding a filter field cannot break this test.
const LIST_ARGS = {
  enabled: true,
  filters: EMPTY_FILTERS,
  view: 'none' as const,
  search: '',
  page: 1,
  pageSize: 50,
  sort: { key: 'CreatedAt', desc: true },
};

describe('crash-report hooks keep derived data referentially stable', () => {
  it('useCrashRows returns the same rows array across re-renders', () => {
    const { result, rerender } = renderHook(() => useCrashRows(LIST_ARGS));
    const first = result.current.rows;
    expect(first).toHaveLength(1);

    rerender();
    expect(result.current.rows).toBe(first);
    // The adapter ran, so this is stability of real work rather than of an empty array.
    expect(first[0].module).toBe('Bannerlord.Harmony');
  });

  it('useCrashRows keeps the pager object stable too', () => {
    const { result, rerender } = renderHook(() => useCrashRows(LIST_ARGS));
    const first = result.current.pager;
    rerender();
    expect(result.current.pager).toBe(first);
    expect(first.total).toBe(120);
  });

  it('useCrashGroups returns the same groups array across re-renders', () => {
    const { result, rerender } = renderHook(() =>
      useCrashGroups({
        enabled: true,
        filters: LIST_ARGS.filters,
        view: 'none',
        page: 1,
        pageSize: 50,
        sort: { key: 'Latest', desc: true },
      }),
    );
    const first = result.current.groups;
    expect(first).toHaveLength(1);
    rerender();
    expect(result.current.groups).toBe(first);
    expect(first[0].count).toBe(7);
  });

  // The grid's column defs list `mutations` as a dependency, so a fresh object per render would
  // rebuild the whole TanStack table on every keystroke.
  it('useCrashStatusMutations is stable across re-renders', () => {
    const { result, rerender } = renderHook(() => useCrashStatusMutations());
    const first = result.current;
    rerender();
    expect(result.current).toBe(first);
    expect(typeof first.resolveGroup).toBe('function');
  });

  it('useInvalidateCrashReports is stable across re-renders', () => {
    const { result, rerender } = renderHook(() => useInvalidateCrashReports());
    const first = result.current;
    rerender();
    expect(result.current).toBe(first);
  });

  it('useSavedViews does not re-parse payloads on every render', () => {
    const { result, rerender } = renderHook(() => useSavedViews());
    const first = result.current.views;
    rerender();
    expect(result.current.views).toBe(first);
    // Same call also proves the legacy `mv` payload is folded into the module filter.
    expect(first[0].filters.module).toBe('Bannerlord.Harmony@v2.4.2');
  });

  // The legacy `mv` key is deleted, not merely overridden: otherwise it rides into filter state and
  // back out through "Save current view", where a second fold yields `X@v@v`.
  it('drops the legacy mv key so re-saving a migrated view cannot fold it twice', () => {
    const { result } = renderHook(() => useSavedViews());
    const filters = result.current.views[0].filters;

    expect(filters).not.toHaveProperty('mv');
    // Nothing retired is left to be re-serialized: every surviving key is a current filter field.
    expect(Object.keys(filters).filter((k) => !(k in EMPTY_FILTERS))).toEqual([]);
  });
});
