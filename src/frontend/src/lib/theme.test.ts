import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { applyTheme, getStoredThemePreference, resolveTheme, setThemePreference } from './theme';

// jsdom has no matchMedia; stub it so 'system' can be resolved deterministically.
function stubMatchMedia(prefersDark: boolean) {
  window.matchMedia = vi.fn().mockImplementation((query: string) => ({
    matches: prefersDark,
    media: query,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    addListener: vi.fn(),
    removeListener: vi.fn(),
    dispatchEvent: vi.fn(),
    onchange: null,
  })) as unknown as typeof window.matchMedia;
}

describe('theme', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.className = '';
    stubMatchMedia(false);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('defaults to light when nothing is stored', () => {
    expect(getStoredThemePreference()).toBe('light');
  });

  it('applies the butr-dark class only for dark', () => {
    applyTheme('dark');
    expect(document.documentElement.classList.contains('butr-dark')).toBe(true);
    applyTheme('light');
    expect(document.documentElement.classList.contains('butr-dark')).toBe(false);
  });

  it('persists and reflects the stored preference', () => {
    setThemePreference('dark');
    expect(getStoredThemePreference()).toBe('dark');
    expect(document.documentElement.classList.contains('butr-dark')).toBe(true);
  });

  it('resolves system to the OS preference', () => {
    stubMatchMedia(true);
    expect(resolveTheme('system')).toBe('dark');
    stubMatchMedia(false);
    expect(resolveTheme('system')).toBe('light');
  });

  it('applies the OS theme when the preference is system', () => {
    stubMatchMedia(true);
    setThemePreference('system');
    expect(getStoredThemePreference()).toBe('system');
    expect(document.documentElement.classList.contains('butr-dark')).toBe(true);
  });
});
