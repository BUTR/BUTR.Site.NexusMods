import { STORAGE_KEYS, readString, writeString } from '@/lib/storage';

// The resolved theme applied to the DOM.
export type Theme = 'light' | 'dark';
// What the user picked; 'system' follows the OS's prefers-color-scheme.
export type ThemePreference = Theme | 'system';

const DARK_QUERY = '(prefers-color-scheme: dark)';

function systemPrefersDark(): boolean {
  return (
    typeof window !== 'undefined' &&
    typeof window.matchMedia === 'function' &&
    window.matchMedia(DARK_QUERY).matches
  );
}

export function getStoredThemePreference(): ThemePreference {
  const stored = readString(STORAGE_KEYS.theme);
  return stored === 'dark' || stored === 'system' ? stored : 'light';
}

export function resolveTheme(pref: ThemePreference): Theme {
  if (pref === 'system') return systemPrefersDark() ? 'dark' : 'light';
  return pref;
}

export function applyTheme(theme: Theme): void {
  document.documentElement.classList.toggle('butr-dark', theme === 'dark');
}

export function setThemePreference(pref: ThemePreference): void {
  writeString(STORAGE_KEYS.theme, pref);
  applyTheme(resolveTheme(pref));
}

function watchSystemTheme(): () => void {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return () => {};
  const mq = window.matchMedia(DARK_QUERY);
  const handler = () => {
    if (getStoredThemePreference() === 'system') applyTheme(mq.matches ? 'dark' : 'light');
  };
  mq.addEventListener('change', handler);
  return () => mq.removeEventListener('change', handler);
}

// Apply the stored preference and keep it in sync with the OS. Call once at startup.
export function initTheme(): void {
  applyTheme(resolveTheme(getStoredThemePreference()));
  watchSystemTheme();
}
