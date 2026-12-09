import type { DateFilter } from '@/components/app/dateRange';

export interface CrashFilters {
  /** Bare id or `id@version`; both forms go through the single server-side `Module` term. */
  module: string | null;
  game: string | null;
  /** Exact indexed type; the free-text `search` substring-scans the exception body instead. */
  exceptionType: string | null;
  fp: string | null;
  /** Opaque "{providerType}_{modId}" pair from the Mod autocomplete (ModPairs@= server-side). */
  mod: string | null;
  /** Display label for the mod pill (the listing name). */
  modName: string | null;
  /** Group-level fingerprint status (display string, FingerprintStatus== server-side). */
  fps: string | null;
  date: DateFilter | null;
}

export const EMPTY_FILTERS: CrashFilters = {
  module: null,
  game: null,
  exceptionType: null,
  fp: null,
  mod: null,
  modName: null,
  fps: null,
  date: null,
};

// Numeric compare so `v1.2.9` precedes `v1.2.11`, independent of the order storage returns.
export function sortGameVersions(versions: readonly string[]): string[] {
  return [...versions].sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));
}

/** The newest build a group crashed on, and the older ones, for the "+N others" note. */
export function splitNewestGameVersion(versions: readonly string[]): {
  newest: string | null;
  older: string[];
} {
  const sorted = sortGameVersions(versions);
  return { newest: sorted.at(-1) ?? null, older: sorted.slice(0, -1) };
}

/** Splits a module filter into its parts for display; `version` is null for a bare module id. */
export function splitModuleFilter(value: string): { module: string; version: string | null } {
  const at = value.lastIndexOf('@');
  return at > 0 && at < value.length - 1
    ? { module: value.slice(0, at), version: value.slice(at + 1) }
    : { module: value, version: null };
}

/** Joins a module id and an optional version into the single filter value the server expects. */
export function joinModuleFilter(module: string, version?: string | null): string {
  return version ? `${module}@${version}` : module;
}

/** A `@` after the first character splits module from version; a leading `@` is not a split. */
export function parseModuleQuery(query: string): {
  pairMode: boolean;
  modulePart: string;
  versionPart: string;
} {
  const at = query.lastIndexOf('@');
  return at > 0
    ? { pairMode: true, modulePart: query.slice(0, at), versionPart: query.slice(at + 1) }
    : { pairMode: false, modulePart: query, versionPart: '' };
}

/** Folds the retired standalone `mv` field into `module` for older saved views and deep links. */
export function migrateModuleFilter<T extends { module?: string | null; mv?: string | null }>(
  source: T,
): { module: string | null } {
  const module = source.module ?? null;
  const mv = source.mv ?? null;
  return { module: module && mv ? joinModuleFilter(module, mv) : module };
}

// Saved-view payloads may carry retired values; buildCrashSieve ignores anything it does not know.
export type BuiltinView = 'all-new' | 'recent' | 'recent30' | 'none';

export function hasActiveFilters(f: CrashFilters): boolean {
  return Boolean(f.module || f.game || f.exceptionType || f.fp || f.mod || f.fps || f.date);
}

// Only the mod filter has nothing to match in a group row; module is hashed into the fingerprint
// and the rollup keeps the full set of game versions.
export function filtersUnsupportedWhenGrouped(f: CrashFilters): string[] {
  const unsupported: string[] = [];
  if (f.mod) unsupported.push('Mod');
  return unsupported;
}

export type ViewMode = 'grouped' | 'list';

/** Persisted server-side per user (see useSavedViews). */
export interface CustomView {
  id: string;
  name: string;
  filters: CrashFilters;
  search: string;
  view: BuiltinView;
  /** Null for views saved before the mode was recorded and not evidently list-only. */
  mode: ViewMode | null;
}

/**
 * The mode a saved view was made in. Older payloads did not record it; a view using something
 * only the list can apply was evidently made there, and the rest keep the current mode.
 */
export function savedViewMode(payload: {
  mode?: unknown;
  view: BuiltinView;
  filters: CrashFilters;
}): ViewMode | null {
  if (payload.mode === 'grouped' || payload.mode === 'list') return payload.mode;
  if (
    payload.view === 'all-new' ||
    payload.filters.fp ||
    filtersUnsupportedWhenGrouped(payload.filters).length > 0
  )
    return 'list';
  return null;
}

/** Matches the server's limit on a saved view name. */
export const VIEW_NAME_MAX = 256;

/** Why `name` cannot be saved, or null when it can. Names compare trimmed and case-insensitively. */
export function viewNameProblem(
  name: string,
  existing: readonly { name: string }[],
): string | null {
  const trimmed = name.trim();
  if (!trimmed) return 'Enter a name for the view.';
  if (trimmed.length > VIEW_NAME_MAX) return `Use at most ${VIEW_NAME_MAX} characters.`;
  const key = trimmed.toLocaleLowerCase();
  const clash = existing.find((v) => v.name.trim().toLocaleLowerCase() === key);
  if (clash) return `A view named “${clash.name.trim()}” already exists.`;
  return null;
}
