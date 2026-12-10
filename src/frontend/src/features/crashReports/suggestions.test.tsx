import { describe, it, expect, vi } from 'vitest';
import { renderHook } from '@testing-library/react';

// Alternative-module entries in pair mode refine the query rather than applying a bare module
// filter, which would abandon the version being pinned.

const MODULES = ['Bannerlord.ButterLib', 'Bannerlord.ButterLib.HotKeys'];
const VERSIONS = ['v2.9.17', 'v2.9.18'];

const envelope = <T,>(value: T) => ({ data: { data: { value } } });

vi.mock('@/api/generated/autocomplete/autocomplete', () => ({
  useAutocompleteModuleIds: () => envelope(MODULES),
  useAutocompleteModuleVersions: () => envelope(VERSIONS),
  useAutocompleteExceptionTypes: () => ({ data: undefined }),
  useAutocompleteModNames: () => ({ data: undefined }),
  useAutocompleteGameVersions: () => ({ data: undefined }),
}));

vi.mock('@tanstack/react-query', () => ({
  useQueryClient: () => ({ invalidateQueries: vi.fn() }),
}));

const { useCrashSuggestions } = await import('./api');

const APPLY = { module: vi.fn(), mod: vi.fn(), game: vi.fn(), exceptionType: vi.fn() };

/** `useDebounced` seeds its state with the live value, so the first render sees the query. */
function suggestFor(query: string, activeModule: string | null = null) {
  const { result } = renderHook(() => useCrashSuggestions(query, activeModule, APPLY));
  return result.current;
}

describe('crash-report search suggestions in pair mode', () => {
  it('offers the resolved module’s versions as appliable pairs', () => {
    const { suggestions } = suggestFor('Bannerlord.ButterLib@');
    const pairs = suggestions.filter((s) => s.kind === 'Module @ version');

    expect(pairs.map((s) => s.label)).toEqual([
      'Bannerlord.ButterLib@v2.9.17',
      'Bannerlord.ButterLib@v2.9.18',
    ]);
    // These entries filter, so each carries an apply callback rather than a refinement.
    for (const pair of pairs) {
      expect(pair.refine).toBeUndefined();
      expect(pair.onSelect).toBeTypeOf('function');
    }
  });

  it('offers the other matching module as a refinement, not as a filter', () => {
    const { suggestions } = suggestFor('Bannerlord.ButterLib@');
    const alternative = suggestions.find((s) => s.label === 'Bannerlord.ButterLib.HotKeys');

    expect(alternative).toBeDefined();
    expect(alternative?.note).toBe('switch module');
    // Rewrites the query to pin a version on that module; it applies nothing on its own.
    expect(alternative?.refine).toBe('Bannerlord.ButterLib.HotKeys@');
    expect(alternative?.onSelect).toBeUndefined();
    // The same text the arrow keys write, so both paths land on one query.
    expect(alternative?.completion).toBe('Bannerlord.ButterLib.HotKeys@');
  });

  it('applies a module directly when no version is being pinned', () => {
    const { suggestions } = suggestFor('ButterLib');
    const module = suggestions.find((s) => s.kind === 'Module');

    expect(module?.refine).toBeUndefined();
    expect(module?.onSelect).toBeTypeOf('function');
  });
});
