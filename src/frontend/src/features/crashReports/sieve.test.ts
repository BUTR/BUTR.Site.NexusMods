import { describe, it, expect } from 'vitest';
import {
  EMPTY_FILTERS,
  filtersUnsupportedWhenGrouped,
  hasActiveFilters,
  type CrashFilters,
} from './logic';
import { buildCrashSieve, buildGroupedSieve } from './api';
import { presetDateFilter, rangeDateFilter } from '@/components/app/dateRange';

// The filter DSL silently drops a term whose name it cannot resolve, so the filter-to-term mapping
// is pinned here; `ExceptionType==` must not fall back to the slower free-text `Exception@=*` scan.
const filters = (patch: Partial<CrashFilters>): CrashFilters => ({ ...EMPTY_FILTERS, ...patch });

describe('buildCrashSieve', () => {
  it('maps an exception type to the exact indexed term, not a body search', () => {
    const sieve = buildCrashSieve(
      filters({ exceptionType: 'System.NullReferenceException' }),
      'none',
      '',
    );
    expect(sieve).toContain('ExceptionType==System.NullReferenceException');
    expect(sieve).not.toContain('Exception@=*');
  });

  it('keeps free-text search on the exception body', () => {
    const sieve = buildCrashSieve(EMPTY_FILTERS, 'none', 'some crash text');
    expect(sieve).toContain('Exception@=*some crash text');
  });

  it('emits both when a type filter and a free-text search are active', () => {
    const sieve = buildCrashSieve(
      filters({ exceptionType: 'System.InvalidOperationException' }),
      'none',
      'ragdoll',
    );
    expect(sieve).toContain('ExceptionType==System.InvalidOperationException');
    expect(sieve).toContain('Exception@=*ragdoll');
  });

  it('maps the game filter to an exact GameVersion term', () => {
    expect(buildCrashSieve(filters({ game: 'v1.2.12' }), 'none', '')).toContain(
      'GameVersion==v1.2.12',
    );
  });

  it('maps the module filter to the single Module term in both forms', () => {
    expect(buildCrashSieve(filters({ module: 'Bannerlord.Harmony' }), 'none', '')).toContain(
      'Module@=Bannerlord.Harmony',
    );
    expect(buildCrashSieve(filters({ module: 'Bannerlord.Harmony@v2.4.2' }), 'none', '')).toContain(
      'Module@=Bannerlord.Harmony@v2.4.2',
    );
  });

  it('produces no filter string when nothing is active', () => {
    expect(buildCrashSieve(EMPTY_FILTERS, 'none', '')).toBeNull();
  });

  it('maps a date range onto both ends of CreatedAt', () => {
    const sieve = buildCrashSieve(
      filters({ date: rangeDateFilter({ from: '2026-07-18', to: '2026-07-20' }) }),
      'none',
      '',
    );
    expect(sieve).toContain('CreatedAt>=2026-07-18T00:00:00.000Z');
    expect(sieve).toContain('CreatedAt<=2026-07-20T23:59:59.999Z');
  });

  it('bounds only the given end of a half-open range', () => {
    const sieve = buildCrashSieve(
      filters({ date: rangeDateFilter({ to: '2026-07-20' }) }),
      'none',
      '',
    );
    expect(sieve).toContain('CreatedAt<=2026-07-20T23:59:59.999Z');
    expect(sieve).not.toContain('CreatedAt>=');
  });

  it('still maps a preset to a lower bound only', () => {
    const sieve = buildCrashSieve(filters({ date: presetDateFilter(7) }), 'none', '');
    expect(sieve).toContain('CreatedAt>=');
    expect(sieve).not.toContain('CreatedAt<=');
  });

  // Reachable from a saved view, which restores a base view and a date together; the list must
  // agree with the grouped builder or the same saved view means different things in the two modes.
  it('lets a picked date replace the recency of the view it was picked in', () => {
    for (const view of ['recent', 'recent30'] as const) {
      const sieve = buildCrashSieve(
        filters({ date: rangeDateFilter({ from: '2020-01-01', to: '2020-01-31' }) }),
        view,
        '',
      );
      expect(sieve).toContain('CreatedAt>=2020-01-01T00:00:00.000Z');
      expect(sieve?.match(/CreatedAt>=/g)).toHaveLength(1);
    }
  });

  // 'All new' is a status, not a recency, so a date narrows it rather than replacing it.
  it('keeps the All new status alongside a picked date', () => {
    const sieve = buildCrashSieve(
      filters({ date: rangeDateFilter({ from: '2020-01-01' }) }),
      'all-new',
      '',
    );
    expect(sieve).toContain('Status==New');
    expect(sieve).toContain('CreatedAt>=2020-01-01T00:00:00.000Z');
  });
});

// Group-level filters must reach the grouped query; per-report ones are reported as inapplicable
// rather than dropped.
describe('buildGroupedSieve', () => {
  it('carries the group-level filters through', () => {
    const sieve = buildGroupedSieve(
      filters({ exceptionType: 'System.NullReferenceException', fp: 'ABC123', fps: 'Unresolved' }),
      'none',
    );
    expect(sieve).toContain('ExceptionType==System.NullReferenceException');
    expect(sieve).toContain('Fingerprint==ABC123');
    expect(sieve).toContain('Status==Unresolved');
  });

  // Groups keep the union of their reports' involved modules and versions, so they can answer this.
  it('carries the module filter through in both forms', () => {
    expect(buildGroupedSieve(filters({ module: 'Bannerlord.Harmony' }), 'none')).toContain(
      'Module@=Bannerlord.Harmony',
    );
    expect(
      buildGroupedSieve(filters({ module: 'Bannerlord.Harmony@v2.4.2.248' }), 'none'),
    ).toContain('Module@=Bannerlord.Harmony@v2.4.2.248');
  });

  // The rollup keeps every game version a group's reports came from, so groups can answer this.
  it('carries the game filter through', () => {
    expect(buildGroupedSieve(filters({ game: 'v1.2.12' }), 'none')).toContain(
      'GameVersion==v1.2.12',
    );
  });

  it('does not emit the per-report filter it cannot answer', () => {
    expect(buildGroupedSieve(filters({ mod: '1_2859' }), 'none')).toBeNull();
  });

  it('maps the built-in recency views onto Latest', () => {
    expect(buildGroupedSieve(EMPTY_FILTERS, 'recent')).toContain('Latest>=');
    expect(buildGroupedSieve(EMPTY_FILTERS, 'recent30')).toContain('Latest>=');
  });

  it('maps a date range onto both ends of Latest', () => {
    const sieve = buildGroupedSieve(
      filters({ date: rangeDateFilter({ from: '2026-07-18', to: '2026-07-20' }) }),
      'none',
    );
    expect(sieve).toContain('Latest>=2026-07-18T00:00:00.000Z');
    expect(sieve).toContain('Latest<=2026-07-20T23:59:59.999Z');
  });

  // Otherwise the view's own cutoff would AND with the picked range and quietly narrow it.
  it('lets a picked date replace the recency of the view it was picked in', () => {
    const sieve = buildGroupedSieve(
      filters({ date: rangeDateFilter({ from: '2020-01-01', to: '2020-01-31' }) }),
      'recent',
    );
    expect(sieve).toContain('Latest>=2020-01-01T00:00:00.000Z');
    expect(sieve?.match(/Latest>=/g)).toHaveLength(1);
  });
});

describe('filtersUnsupportedWhenGrouped', () => {
  it('names only the mod filter, which a group row cannot match', () => {
    expect(filtersUnsupportedWhenGrouped(filters({ mod: '1_2859' }))).toEqual(['Mod']);
  });

  // Module is group-level (it is hashed into the fingerprint), so it must not force the list view.
  it('does not report the module filter, in either form', () => {
    expect(filtersUnsupportedWhenGrouped(filters({ module: 'Bannerlord.Harmony' }))).toEqual([]);
    expect(
      filtersUnsupportedWhenGrouped(filters({ module: 'Bannerlord.Harmony@v2.4.2.248' })),
    ).toEqual([]);
  });

  it('does not report the game filter, now that the rollup keeps the version set', () => {
    expect(filtersUnsupportedWhenGrouped(filters({ game: 'v1.2.12' }))).toEqual([]);
  });

  it('is empty for the other filters the grouped view can express', () => {
    expect(
      filtersUnsupportedWhenGrouped(
        filters({ exceptionType: 'System.Exception', fp: 'ABC', fps: 'Unresolved' }),
      ),
    ).toEqual([]);
  });
});

describe('hasActiveFilters', () => {
  it('counts the exception type, so the pill row is not hidden when only it is set', () => {
    expect(hasActiveFilters(filters({ exceptionType: 'System.Exception' }))).toBe(true);
  });

  it('is false for the empty filter set', () => {
    expect(hasActiveFilters(EMPTY_FILTERS)).toBe(false);
  });
});
