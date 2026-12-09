import { beforeEach, describe, expect, it } from 'vitest';
import {
  clearSteamReturnUrl,
  peekSteamReturnUrl,
  returnUrlTarget,
  safeReturnUrl,
  stashSteamReturnUrl,
} from './returnUrl';

describe('Steam return URL stash', () => {
  beforeEach(() => sessionStorage.clear());

  it('round-trips a same-origin path until cleared', () => {
    stashSteamReturnUrl('/crash-reports?fp=abc');
    expect(peekSteamReturnUrl()).toBe('/crash-reports?fp=abc');
    clearSteamReturnUrl();
    expect(peekSteamReturnUrl()).toBeUndefined();
  });

  it('refuses to stash another origin and clears an older value', () => {
    stashSteamReturnUrl('/mods');
    stashSteamReturnUrl('https://evil.example');
    expect(peekSteamReturnUrl()).toBeUndefined();
  });

  it('re-validates what it reads back', () => {
    sessionStorage.setItem('steam_return_url', '//evil.example');
    expect(peekSteamReturnUrl()).toBeUndefined();
  });
});

describe('returnUrlTarget', () => {
  it('splits path, search and hash', () => {
    const target = returnUrlTarget('/crash-reports?fp=abc#x', (s) => ({ raw: s }));
    expect(target).toEqual({ to: '/crash-reports', search: { raw: '?fp=abc' }, hash: 'x' });
  });
});

describe('safeReturnUrl', () => {
  it('keeps app paths', () => {
    expect(safeReturnUrl('/crash-reports')).toBe('/crash-reports');
    expect(safeReturnUrl('/mods?page=2')).toBe('/mods?page=2');
  });

  it.each([
    'https://evil.example',
    '//evil.example',
    '/\\evil.example',
    'javascript:alert(1)',
    'crash-reports',
    '',
  ])('drops %s', (value) => {
    expect(safeReturnUrl(value)).toBeUndefined();
  });

  it('drops non-strings', () => {
    expect(safeReturnUrl(42)).toBeUndefined();
    expect(safeReturnUrl(undefined)).toBeUndefined();
  });
});
