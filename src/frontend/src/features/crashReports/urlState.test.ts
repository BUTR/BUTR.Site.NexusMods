import { describe, it, expect } from 'vitest';
import { EMPTY_FILTERS } from './logic';
import {
  effectiveMode,
  readCrashSearch,
  validateCrashSearch,
  writeCrashSearch,
  type CrashUrlState,
} from './urlState';

const BASE: CrashUrlState = readCrashSearch({});

describe('crash reports URL state', () => {
  it('writes a bare URL for the default screen', () => {
    expect(writeCrashSearch(BASE)).toEqual({});
  });

  it('round-trips every part of the state', () => {
    const state: CrashUrlState = {
      filters: {
        ...EMPTY_FILTERS,
        module: 'Bannerlord.Harmony@v2.4.2',
        game: 'v1.2.12',
        exceptionType: 'System.NullReferenceException',
        mod: 'NexusModsMod_2006',
        modName: 'Harmony',
        fps: 'Fixed',
        date: { preset: 7, label: 'Last 7 days' },
      },
      q: 'boom',
      view: 'recent30',
      mode: 'list',
      sort: { key: 'GameVersion', desc: false },
      page: 3,
      size: 50,
      sv: 'view-1',
    };
    const search = writeCrashSearch(state);
    // Through the router's validation, as a reload or a pasted link would see it.
    expect(readCrashSearch(validateCrashSearch({ ...search }))).toEqual(state);
  });

  it('drops cleared filters from the URL', () => {
    const withFilter = writeCrashSearch({
      ...BASE,
      filters: { ...EMPTY_FILTERS, exceptionType: 'X' },
    });
    expect(withFilter).toEqual({ exceptionType: 'X' });
    expect(writeCrashSearch({ ...readCrashSearch(withFilter), filters: EMPTY_FILTERS })).toEqual(
      {},
    );
  });

  it('folds the retired mv param into module and never writes it back', () => {
    const state = readCrashSearch(validateCrashSearch({ module: 'A', mv: 'v1' }));
    expect(state.filters.module).toBe('A@v1');
    expect(writeCrashSearch(state)).toEqual({ module: 'A@v1' });
  });

  it('rejects malformed values', () => {
    expect(
      validateCrashSearch({
        view: 'everything',
        mode: 'table',
        page: -2,
        size: 7,
        sort: 'Url; DROP',
        date: { label: 'x' },
      }),
    ).toEqual(validateCrashSearch({}));
  });

  it('reads a numeric-looking text param the router parsed as a number', () => {
    expect(validateCrashSearch({ q: 123, page: '2' })).toMatchObject({ q: '123', page: 2 });
  });
});

describe('effectiveMode', () => {
  it('is grouped by default and list for a pinned fingerprint or a mod filter', () => {
    expect(effectiveMode(BASE)).toBe('grouped');
    expect(effectiveMode({ mode: null, filters: { ...EMPTY_FILTERS, fp: 'F' } })).toBe('list');
    expect(effectiveMode({ mode: null, filters: { ...EMPTY_FILTERS, mod: 'M' } })).toBe('list');
  });

  it('follows an explicit choice', () => {
    expect(effectiveMode({ mode: 'grouped', filters: { ...EMPTY_FILTERS, fp: 'F' } })).toBe(
      'grouped',
    );
    expect(effectiveMode({ mode: 'list', filters: EMPTY_FILTERS })).toBe('list');
  });
});
