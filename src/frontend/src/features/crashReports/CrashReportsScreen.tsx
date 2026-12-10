import { ChevronDown, ExternalLink, Layers, List, ListFilter, Plus, Search, X } from 'lucide-react';
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type MouseEvent as ReactMouseEvent,
} from 'react';
import { useIsFetching } from '@tanstack/react-query';
import { useDebounced } from '@/lib/useDebounced';
import type { ColumnDef } from '@tanstack/react-table';
import { useNavigate, useSearch } from '@tanstack/react-router';
import type { CrashReportRow, CrashReportGroup } from './types';
import {
  EMPTY_FILTERS,
  filtersUnsupportedWhenGrouped,
  hasActiveFilters,
  joinModuleFilter,
  splitModuleFilter,
  splitNewestGameVersion,
  VIEW_NAME_MAX,
  viewNameProblem,
  type CrashFilters,
  type BuiltinView,
  type CustomView,
  type ViewMode,
} from './logic';
import {
  effectiveMode,
  PAGE_SIZES,
  readCrashSearch,
  writeCrashSearch,
  type CrashReportsSearch,
  type CrashUrlState,
} from './urlState';
import {
  useCrashRows,
  useCrashGroups,
  useCrashStats,
  useCrashStatusMutations,
  useSavedViews,
  useCrashSuggestions,
  useInvalidateCrashReports,
} from './api';
import { TextInput } from '@/components/app/TextInput';
import { PageHeader } from '@/components/app/PageHeader';
import { StatTile } from '@/components/app/StatTile';
import { StatusBadge } from '@/components/app/Badge';
import { FilterPill } from '@/components/app/FilterPill';
import { SearchSuggest, type ChangeOrigin } from '@/components/app/SearchSuggest';
import { DateRangeMenu } from '@/components/app/DateRangeMenu';
import { Button } from '@/components/app/Button';
import { RefreshButton } from '@/components/app/RefreshButton';
import { DataGrid, type SortState } from '@/components/app/DataGrid';
import { UserText } from '@/components/app/UserText';
import { Pager } from '@/components/app/Pager';
import { Dropdown } from '@/components/app/Dropdown';
import { PeekPanel } from './PeekPanel';
import { FP_STATUS_ORDER } from '@/components/app/badgeTokens';
import { useToast } from '@/components/app/toast';
import { readSettings } from '@/lib/settings';
import { useAuth } from '@/lib/auth/AuthContext';
import { cn } from '@/lib/cn';

// Grouped filters only on recency (via Latest), so the status-based 'All new' view is list-only.
const LIST_VIEWS: { value: BuiltinView; label: string }[] = [
  { value: 'none', label: 'All' },
  { value: 'all-new', label: 'All new' },
  { value: 'recent', label: 'Last 7 days' },
  { value: 'recent30', label: 'Last 30 days' },
];
const GROUPED_VIEWS: { value: BuiltinView; label: string }[] = [
  { value: 'none', label: 'All' },
  { value: 'recent', label: 'Last 7 days' },
  { value: 'recent30', label: 'Last 30 days' },
];

// Sort keys each mode's server model accepts; anything else (a stale link) falls back to the default.
const LIST_SORTS = [
  'Url',
  'ExceptionType',
  'TopModule',
  'GameVersion',
  'CreatedAt',
  'FingerprintStatus',
];
const GROUPED_SORTS = ['ExceptionType', 'TopModule', 'Count', 'Latest', 'Status'];
const LIST_DEFAULT_SORT: SortState = { key: 'CreatedAt', desc: true };
const GROUPED_DEFAULT_SORT: SortState = { key: 'Latest', desc: true };

function sortFor(state: CrashUrlState): SortState {
  const grouped = effectiveMode(state) === 'grouped';
  const valid = grouped ? GROUPED_SORTS : LIST_SORTS;
  if (state.sort && valid.includes(state.sort.key)) return state.sort;
  return grouped ? GROUPED_DEFAULT_SORT : LIST_DEFAULT_SORT;
}

// 'All new' is list-only; under Grouped it would filter nothing, so it reads as All there.
function viewFor(state: CrashUrlState): BuiltinView {
  const views = effectiveMode(state) === 'grouped' ? GROUPED_VIEWS : LIST_VIEWS;
  return views.some((v) => v.value === state.view) ? state.view : 'none';
}

/** Secondary filter affordance next to a cell value; the row click itself opens the report. */
function CellFilterButton({ title, onFilter }: { title: string; onFilter: () => void }) {
  return (
    <button
      type="button"
      title={title}
      aria-label={title}
      onClick={(e) => {
        e.stopPropagation();
        onFilter();
      }}
      className="flex h-5 w-5 shrink-0 items-center justify-center rounded-[4px] text-tx4 opacity-0 transition-[opacity,color,background-color] hover:bg-hl hover:text-gold-tx focus-visible:opacity-100 group-hover:opacity-100"
    >
      <Search size={12} />
    </button>
  );
}

/** "yyyy-mm-dd HH:mm" stacked as date over a muted time, so the column stays narrow. */
function UtcStamp({ value }: { value: string }) {
  const [date, time] = value.split(' ');
  return (
    <span className="flex flex-col font-mono leading-4 tabular-nums">
      <span className="whitespace-nowrap text-tx2">{date}</span>{' '}
      {time && <span className="text-[12px] text-tx4">{time}</span>}
    </span>
  );
}

export function CrashReportsScreen() {
  const toast = useToast();
  const navigate = useNavigate({ from: '/crash-reports' });

  // The URL is the source of truth for filters, search, view, mode, sort and paging, so reload,
  // back/forward and a copied link all round-trip.
  const urlSearch = useSearch({ from: '/_app/crash-reports' });
  const urlKey = JSON.stringify(urlSearch);

  const [peekId, setPeekId] = useState<string | null>(null);
  const [search, setSearch] = useState(urlSearch.q ?? '');
  // What the queries run on. Unlike `search` (what the box shows) it is not updated by arrow-key
  // completion, so browsing suggestions never re-narrows them or fires a free-text scan.
  const [lookup, setLookup] = useState(urlSearch.q ?? '');

  // Filters name the previous tenant's modules and pages, so a switch clears the URL; until that
  // navigation lands the old params are ignored (adjust-state-during-render).
  const { tenantId } = useAuth();
  const [loadedTenant, setLoadedTenant] = useState(tenantId);
  const [staleUrlKey, setStaleUrlKey] = useState<string | null>(null);
  if (tenantId !== loadedTenant) {
    setLoadedTenant(tenantId);
    setStaleUrlKey(urlKey);
    setSearch('');
    setLookup('');
    setPeekId(null);
  } else if (staleUrlKey !== null && staleUrlKey !== urlKey) {
    setStaleUrlKey(null);
  }
  const ignoringUrl = staleUrlKey !== null && staleUrlKey === urlKey;
  useEffect(() => {
    if (ignoringUrl && urlKey !== '{}') void navigate({ search: {}, replace: true });
  }, [ignoringUrl, urlKey, navigate]);

  const state = useMemo<CrashUrlState>(
    () => readCrashSearch(ignoringUrl ? {} : (JSON.parse(urlKey) as CrashReportsSearch)),
    [urlKey, ignoringUrl],
  );
  const { filters, page, sv: activeCustom } = state;
  const mode = effectiveMode(state);
  const groupByFp = mode === 'grouped';
  const availableViews = groupByFp ? GROUPED_VIEWS : LIST_VIEWS;
  const view = viewFor(state);
  const sort = sortFor(state);
  const [defaultPageSize] = useState(() => readSettings().crashReportsPageSize);
  const pageSize = state.size ?? defaultPageSize;

  // Callbacks in the memoised column defs read the latest state through a ref; `update` also
  // advances it, so two updates in one handler compose instead of the second undoing the first.
  const stateRef = useRef(state);
  // eslint-disable-next-line react-hooks/refs -- latest-value ref keeps the grid memoised across keystrokes
  stateRef.current = state;

  // Discrete choices (filters, views, mode) push a history entry; paging, sorting and committed
  // search text replace the current one.
  const update = useCallback(
    (patch: Partial<CrashUrlState>, { replace = false }: { replace?: boolean } = {}) => {
      const next = { ...stateRef.current, ...patch };
      stateRef.current = next;
      void navigate({ search: writeCrashSearch(next), replace });
    },
    [navigate],
  );

  // The box follows the URL when it changes from outside (back/forward, a saved view, a link).
  const [syncedQ, setSyncedQ] = useState(state.q);
  if (state.q !== syncedQ) {
    setSyncedQ(state.q);
    if (state.q !== lookup) {
      setSearch(state.q);
      setLookup(state.q);
    }
  }

  // Typing reaches the URL (and the queries) only once the debounce settles, as page 1: past its
  // last page the server returns no rows.
  const debouncedSearch = useDebounced(lookup);
  useEffect(() => {
    if (debouncedSearch !== stateRef.current.q)
      update({ q: debouncedSearch, page: 1 }, { replace: true });
  }, [debouncedSearch, update]);

  const commitSearch = useCallback(
    (v: string) => {
      setSearch(v);
      setLookup(v);
      if (v !== stateRef.current.q) update({ q: v, page: 1 }, { replace: true });
    },
    [update],
  );
  const onSearchChange = useCallback((v: string, origin: ChangeOrigin) => {
    setSearch(v);
    if (origin !== 'completion') setLookup(v);
  }, []);
  const clearSearchBox = () => {
    setSearch('');
    setLookup('');
  };

  // A link carrying `mv` without `module` cannot be migrated; the dropped filter is announced
  // rather than silently landing on an unfiltered grid.
  const droppedVersionOnly = Boolean(urlSearch.mv) && !urlSearch.module;
  useEffect(() => {
    if (droppedVersionOnly)
      toast.show(
        'This link filtered by module version alone, which is no longer supported — showing all reports',
        'info',
      );
  }, [droppedVersionOnly, urlSearch.mv, toast]);

  const [peekWidth, setPeekWidth] = useState(() => {
    const saved = Number(localStorage.getItem('cr.peekWidth'));
    return saved >= 360 && saved <= 1200 ? saved : 520;
  });

  // Same column toggles direction; a new column starts descending. Either resets to page 1.
  const onSortChange = useCallback(
    (key: string) => {
      const s = sortFor(stateRef.current);
      update(
        { sort: s.key === key ? { key, desc: !s.desc } : { key, desc: true }, page: 1 },
        { replace: true },
      );
    },
    [update],
  );

  const startResize = (e: ReactMouseEvent<HTMLElement>) => {
    e.preventDefault();
    const row = (e.currentTarget as HTMLElement).parentElement;
    const rowWidth = row ? row.getBoundingClientRect().width : 1200;
    const maxW = Math.max(360, rowWidth - 320); // keep at least ~320px for the list
    const startX = e.clientX;
    const startWidth = peekWidth;
    let current = startWidth;
    const onMove = (ev: MouseEvent) => {
      // Panel is on the right, so dragging left (smaller clientX) widens it.
      current = Math.min(maxW, Math.max(360, startWidth + (startX - ev.clientX)));
      setPeekWidth(current);
    };
    const onUp = () => {
      window.removeEventListener('mousemove', onMove);
      window.removeEventListener('mouseup', onUp);
      document.body.style.userSelect = '';
      try {
        localStorage.setItem('cr.peekWidth', String(current));
      } catch {
        // ignore storage failures (private mode / quota)
      }
    };
    window.addEventListener('mousemove', onMove);
    window.addEventListener('mouseup', onUp);
    document.body.style.userSelect = 'none';
  };

  const { views: customViews, saveView, deleteView, saving: savingViewRequest } = useSavedViews();
  const [savingView, setSavingView] = useState(false);
  const [viewName, setViewName] = useState('');
  const [viewNameError, setViewNameError] = useState<string | null>(null);
  // The save response carries no id, so the new view is highlighted once the list refetch has it.
  const [justSavedName, setJustSavedName] = useState<string | null>(null);
  useEffect(() => {
    if (!justSavedName) return;
    const saved = customViews.find((v) => v.name === justSavedName);
    if (!saved) return;
    // eslint-disable-next-line react-hooks/set-state-in-effect -- one-shot hand-off from the save callback
    setJustSavedName(null);
    if (stateRef.current.sv === null) update({ sv: saved.id }, { replace: true });
  }, [justSavedName, customViews, update]);

  const {
    rows: pageRows,
    pager: listPager,
    query: listQuery,
  } = useCrashRows({
    enabled: !groupByFp,
    filters,
    view,
    search: state.q,
    page,
    pageSize,
    sort,
  });
  const {
    groups,
    pager: groupPager,
    query: groupsQuery,
  } = useCrashGroups({
    enabled: groupByFp,
    filters,
    view,
    page,
    pageSize,
    sort,
  });
  const pager = groupByFp ? groupPager : listPager;
  const stats = useCrashStats();
  const mutations = useCrashStatusMutations();
  const invalidate = useInvalidateCrashReports();
  const crashBusy =
    useIsFetching({ predicate: (q) => String(q.queryKey[0]).startsWith('/api/v1/crash-reports') }) >
    0;

  const pageCount = pager.pageCount;
  const clampedPage = Math.min(page, pageCount);

  const statNew = stats.newThisWeek;
  const statAwaiting = stats.awaitingTriage;
  const statFixed = stats.fixed30d;

  const setFilter = useCallback(
    (patch: Partial<CrashFilters>, extra: Partial<CrashUrlState> = {}) => {
      const current = stateRef.current;
      const next = { ...current.filters, ...patch };
      const base = { filters: next, sv: null, page: 1, view: 'none' as const };

      // A filter the grouped view cannot match on would leave it unchanged, so switch to the list.
      const unsupported = filtersUnsupportedWhenGrouped(next);
      if (effectiveMode(current) === 'grouped' && unsupported.length > 0 && !extra.mode) {
        update({ ...base, mode: 'list', sort: null, ...extra });
        toast.show(
          `Showing individual reports — ${unsupported.join(' / ')} cannot filter groups`,
          'info',
        );
        return;
      }
      update({ ...base, ...extra });
    },
    [toast, update],
  );
  // Stable, because the memoised grid's empty state holds a "Clear filters" button that calls it.
  const resetAll = useCallback(() => {
    setSearch('');
    setLookup('');
    update({ filters: EMPTY_FILTERS, q: '', sv: null, page: 1 });
  }, [update]);

  const setMode = (next: ViewMode) => {
    const current = stateRef.current;
    if (effectiveMode(current) === next) return;
    const views = next === 'grouped' ? GROUPED_VIEWS : LIST_VIEWS;
    update({
      mode: next,
      // Sort keys differ between the modes; a view the other mode lacks falls back to All.
      sort: null,
      view: views.some((v) => v.value === current.view) ? current.view : 'none',
      sv: null,
      page: 1,
    });
  };

  const selectBuiltin = (v: BuiltinView) =>
    update({ view: v, filters: EMPTY_FILTERS, sv: null, page: 1 });
  const selectCustom = (cv: CustomView) => {
    setSearch(cv.search);
    setLookup(cv.search);
    update({
      filters: cv.filters,
      q: cv.search,
      view: cv.view,
      mode: cv.mode ?? stateRef.current.mode,
      sort: null,
      sv: cv.id,
      page: 1,
    });
  };
  const closeSaveView = () => {
    setSavingView(false);
    setViewName('');
    setViewNameError(null);
  };
  const saveCurrentView = () => {
    if (savingViewRequest) return;
    const problem = viewNameProblem(viewName, customViews);
    if (problem) {
      setViewNameError(problem);
      return;
    }
    const name = viewName.trim();
    // Snapshots `lookup`, the committed text, not an arrow-key completion sitting in the box.
    saveView(name, { filters, search: lookup, view, mode }, () => {
      closeSaveView();
      setJustSavedName(name);
      toast.show(`Saved view "${name}"`, 'success');
    });
  };
  const deleteCustom = (id: string) => {
    deleteView(id);
    // The deleted view's state would otherwise stay applied with nothing highlighted.
    if (activeCustom === id) {
      clearSearchBox();
      update({ filters: EMPTY_FILTERS, q: '', view: 'none', sv: null, page: 1 });
    }
  };

  const {
    suggestions,
    hint: searchHint,
    emptyLabel: searchEmptyLabel,
    loading: suggestionsLoading,
  } = useCrashSuggestions(lookup, filters.module, {
    // Each clears the typed text in the same update: left in place it would AND onto the filter as
    // a free-text exception search.
    module: (v) => {
      clearSearchBox();
      setFilter({ module: v }, { q: '' });
    },
    mod: (pair, name) => {
      clearSearchBox();
      setFilter({ mod: pair, modName: name }, { q: '' });
    },
    game: (v) => {
      clearSearchBox();
      setFilter({ game: v }, { q: '' });
    },
    exceptionType: (v) => {
      clearSearchBox();
      setFilter({ exceptionType: v }, { q: '' });
    },
  });

  const inertWhenGrouped = filtersUnsupportedWhenGrouped(filters);

  const peekRow = peekId ? (pageRows.find((r) => r.id === peekId) ?? null) : null;
  const peekIndex = peekRow ? pageRows.findIndex((r) => r.id === peekRow.id) : -1;
  // Known only when the list is pinned to that fingerprint or its group row is loaded.
  const fpCount = !peekRow
    ? null
    : filters.fp === peekRow.fp
      ? listPager.total
      : (groups.find((g) => g.fp === peekRow.fp)?.count ?? null);
  const closePeek = useCallback(() => setPeekId(null), []);

  const ungroupedColumns = useMemo<ColumnDef<CrashReportRow, unknown>[]>(
    () => [
      {
        accessorKey: 'file',
        header: 'File',
        meta: { sortKey: 'Url' },
        cell: ({ row }) => (
          <span className="font-mono text-gold-tx" title={row.original.id}>
            {row.original.file || row.original.id}
          </span>
        ),
      },
      {
        accessorKey: 'exception',
        header: 'Exception',
        meta: { sortKey: 'ExceptionType' },
        cell: ({ getValue }) => {
          const type = getValue<string>();
          if (!type) return <span className="text-tx4">—</span>;
          return (
            <span className="flex items-baseline gap-1">
              <bdi>{type}</bdi>
              <CellFilterButton
                title={`Filter by ${type}`}
                onFilter={() => setFilter({ exceptionType: type })}
              />
            </span>
          );
        },
      },
      {
        accessorKey: 'module',
        // Labeled "Module" rather than "Top module": with a module filter active this shows that
        // module. Sorting keys on TopModule, the only column the server can order by.
        header: 'Module',
        meta: { sortKey: 'TopModule' },
        cell: ({ row }) => {
          const filtered = filters.module ? splitModuleFilter(filters.module) : null;
          const module = filtered?.module ?? row.original.module;
          const version = filtered ? row.original.versions[filtered.module] : row.original.mv;
          if (!module) return <span className="text-tx4">—</span>;
          return (
            <div className="flex items-baseline gap-1">
              <bdi>{module}</bdi>
              {version && (
                <button
                  type="button"
                  title={`Filter by ${module} at ${version}`}
                  onClick={(e) => {
                    e.stopPropagation();
                    setFilter({ module: joinModuleFilter(module, version) });
                  }}
                  className="rounded-pill bg-goldbg px-1.5 py-0.5 font-mono text-[11px] text-gold-tx"
                >
                  {version}
                </button>
              )}
              <CellFilterButton
                title={`Filter by ${module}`}
                onFilter={() => setFilter({ module })}
              />
            </div>
          );
        },
      },
      {
        accessorKey: 'game',
        header: 'Game',
        meta: { sortKey: 'GameVersion' },
        cell: ({ getValue }) => {
          const game = getValue<string>();
          if (!game) return <span className="text-tx4">—</span>;
          return (
            <span className="flex items-baseline gap-1">
              <span className="font-mono">{game}</span>
              <CellFilterButton
                title={`Filter by game ${game}`}
                onFilter={() => setFilter({ game })}
              />
            </span>
          );
        },
      },
      {
        accessorKey: 'date',
        header: 'Date',
        meta: { sortKey: 'CreatedAt' },
        cell: ({ getValue }) => <UtcStamp value={getValue<string>()} />,
      },
      {
        accessorKey: 'status',
        header: 'My status',
        cell: ({ getValue }) => <StatusBadge status={getValue<string>()} />,
      },
      {
        accessorKey: 'fpStatus',
        header: 'Group status',
        meta: { sortKey: 'FingerprintStatus' },
        cell: ({ row }) => (
          <button
            type="button"
            title={`Filter by group status ${row.original.fpStatus}`}
            onClick={(e) => {
              e.stopPropagation();
              setFilter({ fps: row.original.fpStatus });
            }}
          >
            <StatusBadge status={row.original.fpStatus} />
          </button>
        ),
      },
      {
        id: 'open',
        header: '',
        cell: ({ row }) =>
          row.original.url ? (
            <a
              href={row.original.url}
              target="_blank"
              rel="noreferrer"
              onClick={(e) => e.stopPropagation()}
              className="inline-flex items-center gap-1 whitespace-nowrap text-[12px] text-gold-tx"
            >
              Report
              <ExternalLink size={12} />
            </a>
          ) : null,
      },
    ],
    [filters.module, setFilter],
  );

  const groupedColumns = useMemo<ColumnDef<CrashReportGroup, unknown>[]>(
    () => [
      {
        accessorKey: 'fp',
        header: 'Fingerprint',
        cell: ({ getValue }) => (
          <span className="font-mono text-gold-tx">fp:{getValue<string>()}</span>
        ),
      },
      {
        accessorKey: 'exception',
        header: 'Exception',
        meta: { sortKey: 'ExceptionType' },
        cell: ({ getValue }) => <bdi>{getValue<string>()}</bdi>,
      },
      {
        accessorKey: 'module',
        header: 'Top module',
        meta: { sortKey: 'TopModule' },
        cell: ({ row }) => {
          const { module, moduleVersion } = row.original;
          if (!module) return <span className="text-tx4">—</span>;
          return (
            <div className="flex items-baseline gap-1">
              <button
                type="button"
                title={`Filter by ${module}`}
                onClick={(e) => {
                  e.stopPropagation();
                  setFilter({ module });
                }}
                className="text-left hover:text-gold-tx hover:underline"
              >
                <bdi>{module}</bdi>
              </button>
              {moduleVersion && (
                <button
                  type="button"
                  title={`Filter by ${module} at ${moduleVersion}`}
                  onClick={(e) => {
                    e.stopPropagation();
                    setFilter({ module: joinModuleFilter(module, moduleVersion) });
                  }}
                  className="rounded-pill bg-goldbg px-1.5 py-0.5 font-mono text-[11px] text-gold-tx"
                >
                  {moduleVersion}
                </button>
              )}
            </div>
          );
        },
      },
      {
        id: 'games',
        header: 'Game',
        // A group can span several game versions (not part of the fingerprint), so show the newest
        // plus a count of the others.
        cell: ({ row }) => {
          const { newest, older } = splitNewestGameVersion(row.original.games);
          if (!newest) return <span className="text-tx4">—</span>;
          return (
            <div className="flex items-baseline gap-1">
              <button
                type="button"
                title={`Filter by game ${newest}`}
                onClick={(e) => {
                  e.stopPropagation();
                  setFilter({ game: newest });
                }}
                className="font-mono hover:text-gold-tx hover:underline"
              >
                {newest}
              </button>
              {older.length > 0 && (
                <span title={`Also seen on ${older.join(', ')}`} className="text-[11px] text-tx4">
                  +{older.length}
                </span>
              )}
            </div>
          );
        },
      },
      { accessorKey: 'count', header: 'Reports', meta: { sortKey: 'Count' } },
      {
        accessorKey: 'latest',
        header: 'Latest',
        meta: { sortKey: 'Latest' },
        cell: ({ getValue }) => <UtcStamp value={getValue<string>()} />,
      },
      {
        accessorKey: 'status',
        header: 'Status',
        meta: { sortKey: 'Status' },
        cell: ({ getValue }) => <StatusBadge status={getValue<string>()} />,
      },
      {
        id: 'actions',
        header: '',
        cell: ({ row }) => (
          <div className="flex items-center gap-1">
            <Dropdown
              align="right"
              trigger={({ toggle }) => (
                <Button onClick={toggle}>
                  Resolve
                  <ChevronDown size={14} className="text-tx4" />
                </Button>
              )}
              items={FP_STATUS_ORDER.map((s) => ({
                label: s,
                onSelect: () =>
                  mutations.resolveGroup(row.original.fp, s, () =>
                    toast.show(`Group set to ${s}`, 'success'),
                  ),
              }))}
            />
            <Button
              aria-label="View reports"
              title="View reports"
              className="w-8 justify-center px-0"
              onClick={() => setFilter({ fp: row.original.fp }, { mode: 'list', sort: null })}
            >
              <ListFilter />
            </Button>
          </div>
        ),
      },
    ],
    [mutations, toast, setFilter],
  );

  // The grid element is memoised (there is no virtualisation) and `search` is excluded from the
  // deps, since it only feeds the debounced query; typing does not re-render the table.
  const grid = useMemo(
    () =>
      groupByFp ? (
        <DataGrid
          aria-label="Crash report groups"
          columns={groupedColumns}
          data={groups}
          loading={groupsQuery.isLoading}
          error={groupsQuery.error}
          onRetry={invalidate}
          sort={sort}
          onSortChange={onSortChange}
          empty="No reports match this view."
        />
      ) : (
        <DataGrid
          aria-label="Crash reports"
          columns={ungroupedColumns}
          data={pageRows}
          loading={listQuery.isLoading}
          error={listQuery.error}
          onRetry={invalidate}
          rowId={(r) => r.id}
          sort={sort}
          onSortChange={onSortChange}
          onRowClick={(r) => setPeekId(r.id)}
          rowStyle={(r) => ({
            background: peekId === r.id ? 'var(--goldsel)' : undefined,
            boxShadow: peekId === r.id ? 'inset 3px 0 0 var(--gold)' : undefined,
          })}
          empty={
            <span>
              No reports match this view.{' '}
              <button type="button" onClick={resetAll} className="text-gold-tx">
                Clear filters
              </button>
            </span>
          }
        />
      ),
    [
      groupByFp,
      groupedColumns,
      groups,
      groupsQuery.isLoading,
      groupsQuery.error,
      sort,
      onSortChange,
      ungroupedColumns,
      pageRows,
      listQuery.isLoading,
      listQuery.error,
      invalidate,
      peekId,
      resetAll,
    ],
  );

  return (
    <div className="flex h-full flex-col">
      <PageHeader
        title="Crash Reports"
        subtitle="All crash reports for the active game · triage and resolve"
      />

      <div className="grid grid-cols-3 gap-2 px-6 py-2 sm:gap-3">
        <StatTile label="New this week" value={statNew} />
        <StatTile label="Awaiting your triage" value={statAwaiting} tone="gold" />
        <StatTile label="Marked fixed (30 d)" value={statFixed} tone="green" />
      </div>

      <div className="flex flex-wrap items-center gap-2 px-6 py-2">
        <div className="flex min-h-8 min-w-0 max-w-full flex-wrap items-center gap-1 rounded-input bg-seg p-1">
          {availableViews.map((seg) => {
            const active = !activeCustom && view === seg.value;
            return (
              <button
                key={seg.value}
                type="button"
                aria-pressed={active}
                onClick={() => selectBuiltin(seg.value)}
                className={cn(
                  'inline-flex h-6 items-center rounded-[4px] px-3 text-[13px] font-medium transition-colors',
                  active ? 'bg-sf text-tx1 shadow-seg' : 'text-tx3 hover:text-tx1',
                )}
              >
                {seg.label}
              </button>
            );
          })}
          {customViews.map((cv) => {
            const active = activeCustom === cv.id;
            return (
              <span
                key={cv.id}
                className={cn(
                  'flex h-6 min-w-0 max-w-[220px] items-center gap-1 rounded-[4px] px-2 text-[13px] font-medium',
                  active ? 'bg-sf text-tx1 shadow-seg' : 'text-tx3',
                )}
              >
                <button
                  type="button"
                  aria-pressed={active}
                  onClick={() => selectCustom(cv)}
                  title={cv.name}
                  className="flex min-w-0 hover:text-tx1"
                >
                  <UserText title={null}>{cv.name}</UserText>
                </button>
                <button
                  type="button"
                  onClick={() => deleteCustom(cv.id)}
                  aria-label={`Delete view ${cv.name}`}
                  className="flex h-4 w-4 shrink-0 items-center justify-center text-tx4 transition-colors hover:text-danger"
                >
                  <X size={12} />
                </button>
              </span>
            );
          })}
        </div>

        {savingView ? (
          <form
            className="flex flex-wrap items-center gap-1"
            onSubmit={(e) => {
              e.preventDefault();
              saveCurrentView();
            }}
          >
            <TextInput
              className="py-1"
              placeholder="View name"
              aria-label="View name"
              aria-invalid={viewNameError ? true : undefined}
              aria-describedby={viewNameError ? 'cr-view-name-error' : undefined}
              value={viewName}
              maxLength={VIEW_NAME_MAX}
              autoFocus
              onChange={(e) => {
                setViewName(e.target.value);
                setViewNameError(null);
              }}
              onKeyDown={(e) => e.key === 'Escape' && closeSaveView()}
            />
            <Button type="submit" variant="primary" disabled={savingViewRequest}>
              {savingViewRequest ? 'Saving…' : 'Save'}
            </Button>
            <Button variant="ghost" onClick={closeSaveView}>
              Cancel
            </Button>
            {viewNameError && (
              <span id="cr-view-name-error" role="alert" className="text-[12px] text-danger">
                {viewNameError}
              </span>
            )}
          </form>
        ) : (
          <Button variant="dashed" onClick={() => setSavingView(true)}>
            <Plus size={14} />
            Save current view
          </Button>
        )}

        <div className="ml-auto flex min-w-0 max-w-full flex-wrap items-center gap-2">
          <div className="w-full sm:w-[300px]">
            <SearchSuggest
              value={search}
              onChange={onSearchChange}
              // Enter commits an arrow-key completion as free text, as the empty-list hint says.
              onSubmit={commitSearch}
              suggestions={suggestions}
              placeholder="Search exception, module, mod, id…"
              aria-label="Search crash reports"
              width="100%"
              hint={searchHint}
              emptyLabel={searchEmptyLabel}
              loading={suggestionsLoading}
            />
          </div>
          <div className="inline-flex h-8 items-center gap-1 rounded-input bg-seg p-1">
            {(
              [
                { value: 'grouped', label: 'Grouped', icon: Layers },
                { value: 'list', label: 'List', icon: List },
              ] as const
            ).map((opt) => {
              const active = mode === opt.value;
              return (
                <button
                  key={opt.label}
                  type="button"
                  aria-pressed={active}
                  onClick={() => setMode(opt.value)}
                  className={cn(
                    'inline-flex h-6 items-center gap-1.5 rounded-[4px] px-3 text-[13px] font-medium transition-colors',
                    active ? 'bg-sf text-tx1 shadow-seg' : 'text-tx3 hover:text-tx1',
                  )}
                >
                  <opt.icon size={14} />
                  {opt.label}
                </button>
              );
            })}
          </div>
          <DateRangeMenu value={filters.date} onChange={(d) => setFilter({ date: d })} />
          <RefreshButton busy={crashBusy} onClick={() => invalidate()} />
        </div>
      </div>

      {hasActiveFilters(filters) && (
        <div className="flex flex-wrap items-center gap-2 px-6 py-1">
          {/* Two pills when a version is pinned: clearing the version keeps the module, clearing
              the module drops both. */}
          {filters.module && (
            <FilterPill
              family="fmodule"
              label="Module"
              value={splitModuleFilter(filters.module).module}
              onClear={() => setFilter({ module: null })}
            />
          )}
          {filters.game && (
            <FilterPill
              family="fgame"
              label="Game"
              value={filters.game}
              onClear={() => setFilter({ game: null })}
            />
          )}
          {filters.module && splitModuleFilter(filters.module).version && (
            <FilterPill
              family="fmv"
              label="Module version"
              value={splitModuleFilter(filters.module).version!}
              onClear={() => setFilter({ module: splitModuleFilter(filters.module!).module })}
            />
          )}
          {filters.exceptionType && (
            <FilterPill
              family="fexc"
              label="Exception"
              value={filters.exceptionType}
              onClear={() => setFilter({ exceptionType: null })}
            />
          )}
          {filters.mod && (
            <FilterPill
              family="fmod"
              label="Mod"
              value={filters.modName ?? filters.mod}
              onClear={() => setFilter({ mod: null, modName: null })}
            />
          )}
          {filters.date && (
            <FilterPill
              family="fdate"
              label="Date"
              value={filters.date.label}
              onClear={() => setFilter({ date: null })}
            />
          )}
          {filters.fp && (
            <FilterPill
              family="ffp"
              label="fp"
              value={filters.fp}
              mono
              onClear={() => setFilter({ fp: null })}
            />
          )}
          {filters.fps && (
            <FilterPill
              family="ffp"
              label="Group status"
              value={filters.fps}
              onClear={() => setFilter({ fps: null })}
            />
          )}
          {/* Covers re-selecting Grouped after such a filter auto-switched to the list; the pills
              would otherwise be inert without explanation. */}
          {groupByFp && inertWhenGrouped.length > 0 && (
            <span className="text-[12px] text-tx4">
              {inertWhenGrouped.join(' / ')} {inertWhenGrouped.length > 1 ? 'do' : 'does'} not
              filter groups —{' '}
              <button
                type="button"
                onClick={() => setMode('list')}
                className="text-gold-tx hover:underline"
              >
                show individual reports
              </button>
            </span>
          )}
        </div>
      )}

      {/* Fills the remaining viewport so the table scrolls internally and the peek panel is part of
          the layout rather than an overlay. */}
      {/* The floor keeps rows visible on short screens, where the page scrolls instead. */}
      <div className="mx-6 mb-4 mt-2 flex min-h-[360px] flex-1 items-stretch">
        <div className="flex min-w-0 flex-1 flex-col overflow-hidden rounded-card border border-bd1 bg-sf">
          <div className="min-h-0 flex-1 overflow-y-auto">{grid}</div>
          <div className="shrink-0 border-t border-bd2">
            <Pager
              page={clampedPage}
              pageCount={pageCount}
              pageSize={pageSize}
              rangeLabel={`${pager.total === 0 ? 0 : (clampedPage - 1) * pageSize + 1}–${Math.min(clampedPage * pageSize, pager.total)} of ${pager.total.toLocaleString()}`}
              pageSizes={PAGE_SIZES}
              onPage={(p) => update({ page: p }, { replace: true })}
              onPageSize={(s) =>
                update({ size: s === defaultPageSize ? null : s, page: 1 }, { replace: true })
              }
            />
          </div>
        </div>

        {peekRow && (
          <>
            <div
              role="separator"
              aria-orientation="vertical"
              onMouseDown={startResize}
              title="Drag to resize"
              className="group flex w-4 shrink-0 cursor-col-resize items-center justify-center"
            >
              <div className="h-10 w-0.75 rounded-full bg-bd3 transition-colors group-hover:bg-gold" />
            </div>
            <aside
              style={{ width: peekWidth }}
              className="flex h-full shrink-0 flex-col overflow-hidden rounded-card border border-bd1 bg-sf"
            >
              <PeekPanel
                row={peekRow}
                fpCount={fpCount}
                onClose={closePeek}
                onPrev={() => {
                  if (peekIndex > 0) setPeekId(pageRows[peekIndex - 1].id);
                }}
                onNext={() => {
                  if (peekIndex < pageRows.length - 1) setPeekId(pageRows[peekIndex + 1].id);
                }}
                onFilterFp={(fp) => {
                  setFilter({ fp });
                  setPeekId(null);
                }}
                onFilterModule={(module) => {
                  setFilter({ module });
                  setPeekId(null);
                }}
              />
            </aside>
          </>
        )}
      </div>
    </div>
  );
}
