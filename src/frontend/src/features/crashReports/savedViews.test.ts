import { describe, it, expect } from 'vitest';
import { parseViewPayload } from './api';
import { EMPTY_FILTERS } from './logic';

describe('parseViewPayload', () => {
  it('reads the recorded mode', () => {
    const parsed = parseViewPayload(
      JSON.stringify({ filters: EMPTY_FILTERS, search: '', view: 'recent', mode: 'grouped' }),
    );
    expect(parsed?.mode).toBe('grouped');
  });

  it('keeps older payloads working: missing fields default, list-only views open as a list', () => {
    expect(parseViewPayload(JSON.stringify({ filters: { game: 'v1' }, view: 'all-new' }))).toEqual({
      filters: { ...EMPTY_FILTERS, game: 'v1' },
      search: '',
      view: 'all-new',
      mode: 'list',
    });
    expect(parseViewPayload(JSON.stringify({ filters: {}, search: 'x', view: 'none' }))?.mode).toBe(
      null,
    );
  });

  it('folds a retired mv filter once', () => {
    const parsed = parseViewPayload(
      JSON.stringify({ filters: { module: 'A', mv: 'v1' }, search: '', view: 'none' }),
    );
    expect(parsed?.filters.module).toBe('A@v1');
    expect(parsed?.filters).not.toHaveProperty('mv');
  });

  it('skips a payload that is not JSON', () => {
    expect(parseViewPayload('{')).toBeNull();
  });
});
