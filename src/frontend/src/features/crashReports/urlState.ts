import type { DateFilter } from '@/components/app/dateRange';
import {
  EMPTY_FILTERS,
  filtersUnsupportedWhenGrouped,
  migrateModuleFilter,
  type BuiltinView,
  type CrashFilters,
  type ViewMode,
} from './logic';

/** The crash-reports screen state as it appears in the URL; every field is optional. */
export interface CrashReportsSearch {
  /** Module filter: a bare id, or `id@version` to pin a version. */
  module?: string;
  game?: string;
  /** Exact exception type (`ExceptionType==`). */
  exceptionType?: string;
  /** @deprecated Folded into `module` as `module@mv`; still parsed so older links keep working. */
  mv?: string;
  fp?: string;
  /** Mod filter: opaque "{providerType}_{modId}" pair (ModPairs@=). */
  mod?: string;
  /** Display name for the mod pill (optional companion to `mod`). */
  modn?: string;
  /** Group status filter (display string). */
  fps?: string;
  date?: DateFilter;
  q?: string;
  view?: Exclude<BuiltinView, 'none'>;
  mode?: ViewMode;
  /** Server sort, `-Key` for descending. */
  sort?: string;
  page?: number;
  size?: number;
  /** Id of the saved view the state came from, for its highlight. */
  sv?: string;
}

export interface CrashUrlState {
  filters: CrashFilters;
  q: string;
  view: BuiltinView;
  /** Null: not chosen, so the filters decide (see `effectiveMode`). */
  mode: ViewMode | null;
  sort: { key: string; desc: boolean } | null;
  page: number;
  size: number | null;
  sv: string | null;
}

// Every size Settings offers for this screen.
export const PAGE_SIZES = [10, 25, 50, 100];
const VIEWS: readonly BuiltinView[] = ['all-new', 'recent', 'recent30'];

// The router parses first-level values as JSON, so a hand-typed `?q=123` arrives as a number.
const str = (v: unknown): string | undefined =>
  typeof v === 'string' && v.length > 0
    ? v
    : typeof v === 'number' && Number.isFinite(v)
      ? String(v)
      : undefined;

const posInt = (v: unknown): number | undefined => {
  const n = typeof v === 'string' ? Number(v) : v;
  return typeof n === 'number' && Number.isInteger(n) && n > 0 ? n : undefined;
};

function dateFilter(v: unknown): DateFilter | undefined {
  if (!v || typeof v !== 'object') return undefined;
  const d = v as Record<string, unknown>;
  if (typeof d.label !== 'string') return undefined;
  const out: DateFilter = { label: d.label };
  if (typeof d.preset === 'number' && d.preset >= 0) out.preset = d.preset;
  for (const k of ['from', 'to', 'fromTime', 'toTime'] as const) {
    if (typeof d[k] === 'string') out[k] = d[k];
  }
  return out.preset !== undefined || out.from || out.to ? out : undefined;
}

/** Route `validateSearch`: drops anything malformed so a bad link lands on a working screen. */
export function validateCrashSearch(search: Record<string, unknown>): CrashReportsSearch {
  const view = str(search.view);
  const mode = str(search.mode);
  const size = posInt(search.size);
  return {
    module: str(search.module),
    game: str(search.game),
    exceptionType: str(search.exceptionType),
    mv: str(search.mv),
    fp: str(search.fp),
    mod: str(search.mod),
    modn: str(search.modn),
    fps: str(search.fps),
    date: dateFilter(search.date),
    q: str(search.q),
    view: VIEWS.includes(view as BuiltinView) ? (view as CrashReportsSearch['view']) : undefined,
    mode: mode === 'grouped' || mode === 'list' ? mode : undefined,
    sort: /^-?[A-Za-z]+$/.test(str(search.sort) ?? '') ? str(search.sort) : undefined,
    page: posInt(search.page),
    size: size && PAGE_SIZES.includes(size) ? size : undefined,
    sv: str(search.sv),
  };
}

export function readCrashSearch(s: CrashReportsSearch): CrashUrlState {
  const sort = s.sort ? { key: s.sort.replace(/^-/, ''), desc: s.sort.startsWith('-') } : null;
  return {
    filters: {
      ...EMPTY_FILTERS,
      // `mv` is retired but older deep links still pass it separately.
      ...migrateModuleFilter(s),
      game: s.game ?? null,
      exceptionType: s.exceptionType ?? null,
      fp: s.fp ?? null,
      mod: s.mod ?? null,
      modName: s.mod ? (s.modn ?? null) : null,
      fps: s.fps ?? null,
      date: s.date ?? null,
    },
    q: s.q ?? '',
    view: s.view ?? 'none',
    mode: s.mode ?? null,
    sort,
    page: s.page ?? 1,
    size: s.size ?? null,
    sv: s.sv ?? null,
  };
}

/** Omits defaults, so the plain screen has a bare URL and links stay short. */
export function writeCrashSearch(state: CrashUrlState): CrashReportsSearch {
  const f = state.filters;
  const out: CrashReportsSearch = {
    module: f.module ?? undefined,
    game: f.game ?? undefined,
    exceptionType: f.exceptionType ?? undefined,
    fp: f.fp ?? undefined,
    mod: f.mod ?? undefined,
    modn: f.mod ? (f.modName ?? undefined) : undefined,
    fps: f.fps ?? undefined,
    date: f.date ?? undefined,
    q: state.q.trim() ? state.q : undefined,
    view: state.view === 'none' ? undefined : state.view,
    mode: state.mode ?? undefined,
    sort: state.sort ? `${state.sort.desc ? '-' : ''}${state.sort.key}` : undefined,
    page: state.page > 1 ? state.page : undefined,
    size: state.size ?? undefined,
    sv: state.sv ?? undefined,
  };
  // Absent keys rather than `undefined` values, so equal states compare (and serialise) equal.
  for (const key of Object.keys(out) as (keyof CrashReportsSearch)[])
    if (out[key] === undefined) delete out[key];
  return out;
}

/**
 * Grouped unless chosen otherwise, or unless the filters need individual reports: a pinned
 * fingerprint asks for that group's reports, and a mod filter cannot match a group row.
 */
export function effectiveMode(state: Pick<CrashUrlState, 'mode' | 'filters'>): ViewMode {
  if (state.mode) return state.mode;
  return state.filters.fp || filtersUnsupportedWhenGrouped(state.filters).length > 0
    ? 'list'
    : 'grouped';
}
