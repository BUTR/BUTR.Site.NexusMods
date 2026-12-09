import { describe, it, expect } from 'vitest';
import {
  EMPTY_FILTERS,
  joinModuleFilter,
  savedViewMode,
  VIEW_NAME_MAX,
  viewNameProblem,
  migrateModuleFilter,
  parseModuleQuery,
  sortGameVersions,
  splitModuleFilter,
  splitNewestGameVersion,
} from './logic';

describe('splitModuleFilter', () => {
  it('reads a bare module id as having no version', () => {
    expect(splitModuleFilter('Bannerlord.Harmony')).toEqual({
      module: 'Bannerlord.Harmony',
      version: null,
    });
  });

  it('splits a pinned version off the module id', () => {
    expect(splitModuleFilter('Bannerlord.Harmony@v2.4.2')).toEqual({
      module: 'Bannerlord.Harmony',
      version: 'v2.4.2',
    });
  });

  it('splits on the last @, so a version containing one survives', () => {
    expect(splitModuleFilter('Some.Module@v1.0@beta')).toEqual({
      module: 'Some.Module@v1.0',
      version: 'beta',
    });
  });

  it('treats a dangling @ as part of the id rather than an empty version', () => {
    expect(splitModuleFilter('Bannerlord.Harmony@')).toEqual({
      module: 'Bannerlord.Harmony@',
      version: null,
    });
    expect(splitModuleFilter('@v1.0.0')).toEqual({ module: '@v1.0.0', version: null });
  });
});

// Independent of input order: the incremental writer appends in arrival order, so an older build
// can sit last.
describe('splitNewestGameVersion', () => {
  it('picks the newest build by version order, not by position', () => {
    // An older build appended last, as the incremental writer produces.
    const stored = ['v1.2.11', 'v1.2.12', 'v1.2.9'];
    expect(splitNewestGameVersion(stored)).toEqual({
      newest: 'v1.2.12',
      older: ['v1.2.9', 'v1.2.11'],
    });
  });

  it('is unaffected by the order it receives', () => {
    const a = splitNewestGameVersion(['v1.2.9', 'v1.2.12', 'v1.2.11']);
    const b = splitNewestGameVersion(['v1.2.12', 'v1.2.11', 'v1.2.9']);
    expect(a).toEqual(b);
    expect(a.newest).toBe('v1.2.12');
  });

  // The backfilled order is numeric; it must give the same answer as the unsorted case.
  it('agrees with the freshly backfilled order', () => {
    expect(splitNewestGameVersion(['v1.2.9', 'v1.2.11', 'v1.2.12']).newest).toBe('v1.2.12');
  });

  it('handles a double-digit minor as well as a double-digit patch', () => {
    expect(splitNewestGameVersion(['v1.9.0', 'v1.10.0']).newest).toBe('v1.10.0');
    expect(splitNewestGameVersion(['v1.2.2', 'v1.2.10']).newest).toBe('v1.2.10');
  });

  it('reports no newest build for an empty set, which the rollup can hold', () => {
    expect(splitNewestGameVersion([])).toEqual({ newest: null, older: [] });
  });

  it('leaves a single build with nothing in the "+N others" note', () => {
    expect(splitNewestGameVersion(['v1.2.12'])).toEqual({ newest: 'v1.2.12', older: [] });
  });
});

describe('sortGameVersions', () => {
  it('orders numerically and does not mutate its input', () => {
    const input = ['v1.2.11', 'v1.2.9', 'v1.2.12'];
    expect(sortGameVersions(input)).toEqual(['v1.2.9', 'v1.2.11', 'v1.2.12']);
    expect(input).toEqual(['v1.2.11', 'v1.2.9', 'v1.2.12']);
  });
});

describe('joinModuleFilter', () => {
  it('round-trips through splitModuleFilter', () => {
    const joined = joinModuleFilter('Bannerlord.Harmony', 'v2.4.2');
    expect(joined).toBe('Bannerlord.Harmony@v2.4.2');
    expect(splitModuleFilter(joined)).toEqual({
      module: 'Bannerlord.Harmony',
      version: 'v2.4.2',
    });
  });

  it('omits the version when there is none', () => {
    expect(joinModuleFilter('Bannerlord.Harmony')).toBe('Bannerlord.Harmony');
    expect(joinModuleFilter('Bannerlord.Harmony', null)).toBe('Bannerlord.Harmony');
    expect(joinModuleFilter('Bannerlord.Harmony', '')).toBe('Bannerlord.Harmony');
  });
});

describe('parseModuleQuery', () => {
  it('treats a query with no @ as a plain module search', () => {
    expect(parseModuleQuery('Harmony')).toEqual({
      pairMode: false,
      modulePart: 'Harmony',
      versionPart: '',
    });
  });

  it('enters pair mode as soon as @ is typed, before any version', () => {
    expect(parseModuleQuery('Bannerlord.Harmony@')).toEqual({
      pairMode: true,
      modulePart: 'Bannerlord.Harmony',
      versionPart: '',
    });
  });

  it('splits the module and the partially typed version', () => {
    expect(parseModuleQuery('Bannerlord.Harmony@v2.4')).toEqual({
      pairMode: true,
      modulePart: 'Bannerlord.Harmony',
      versionPart: 'v2.4',
    });
  });

  // Nothing to pin a version to, so this stays a plain search rather than an empty-module pair.
  it('does not treat a leading @ as a split', () => {
    expect(parseModuleQuery('@v2.4')).toEqual({
      pairMode: false,
      modulePart: '@v2.4',
      versionPart: '',
    });
  });

  it('splits on the last @ so the version wins the tie', () => {
    expect(parseModuleQuery('A@B@C')).toEqual({
      pairMode: true,
      modulePart: 'A@B',
      versionPart: 'C',
    });
  });

  it('agrees with splitModuleFilter on a complete pair', () => {
    const parsed = parseModuleQuery('Bannerlord.Harmony@v2.4.2');
    const split = splitModuleFilter('Bannerlord.Harmony@v2.4.2');
    expect(parsed.modulePart).toBe(split.module);
    expect(parsed.versionPart).toBe(split.version);
  });
});

describe('migrateModuleFilter', () => {
  it('folds a legacy standalone mv into the module filter', () => {
    expect(migrateModuleFilter({ module: 'Bannerlord.Harmony', mv: 'v2.4.2' })).toEqual({
      module: 'Bannerlord.Harmony@v2.4.2',
    });
  });

  it('leaves a module-only filter alone', () => {
    expect(migrateModuleFilter({ module: 'Bannerlord.Harmony' })).toEqual({
      module: 'Bannerlord.Harmony',
    });
  });

  // A version with no module has nothing to attach to; it is dropped, not promoted to a module id.
  it('drops a version that has no module to attach to', () => {
    expect(migrateModuleFilter({ mv: 'v2.4.2' })).toEqual({ module: null });
  });

  it('normalises absent fields to null', () => {
    expect(migrateModuleFilter({})).toEqual({ module: null });
    expect(migrateModuleFilter({ module: null, mv: null })).toEqual({ module: null });
  });

  it('is idempotent on an already-migrated filter', () => {
    const once = migrateModuleFilter({ module: 'Bannerlord.Harmony', mv: 'v2.4.2' });
    expect(migrateModuleFilter(once)).toEqual(once);
  });
});

describe('saved views', () => {
  it('keeps a recorded mode', () => {
    expect(savedViewMode({ mode: 'grouped', view: 'none', filters: EMPTY_FILTERS })).toBe(
      'grouped',
    );
  });

  it('infers list for older views that only the list can apply', () => {
    expect(savedViewMode({ view: 'all-new', filters: EMPTY_FILTERS })).toBe('list');
    expect(savedViewMode({ view: 'none', filters: { ...EMPTY_FILTERS, mod: 'M' } })).toBe('list');
    expect(savedViewMode({ view: 'none', filters: { ...EMPTY_FILTERS, fp: 'F' } })).toBe('list');
  });

  it('leaves other older views to the current mode', () => {
    expect(savedViewMode({ view: 'recent', filters: EMPTY_FILTERS })).toBeNull();
  });

  it('refuses empty, duplicate and over-long names', () => {
    const existing = [{ name: 'Harmony crashes' }];
    expect(viewNameProblem('  ', existing)).toMatch(/Enter a name/);
    expect(viewNameProblem(' harmony CRASHES ', existing)).toMatch(/already exists/);
    expect(viewNameProblem('x'.repeat(VIEW_NAME_MAX + 1), existing)).toMatch(/at most 256/);
    expect(viewNameProblem('New view', existing)).toBeNull();
  });
});
