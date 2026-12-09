/**
 * Accepts only a same-origin path: one leading `/`, not `//` or `/\`, which browsers read as another host, and no
 * scheme. Anything else is dropped so the caller falls back to its default page.
 */
export function safeReturnUrl(value: unknown): string | undefined {
  if (typeof value !== 'string') return undefined;
  if (!value.startsWith('/') || value.startsWith('//') || value.includes('\\')) return undefined;
  try {
    const url = new URL(value, 'http://origin.invalid');
    return url.origin === 'http://origin.invalid' ? value : undefined;
  } catch {
    return undefined;
  }
}

/** Navigation target for a validated return URL; `to` takes a path only, so search and hash go separately. */
export function returnUrlTarget(
  returnUrl: string,
  parseSearch: (search: string) => unknown,
): { to: string; search: never; hash: string | undefined } {
  const url = new URL(returnUrl, 'http://origin.invalid');
  return {
    to: url.pathname,
    search: parseSearch(url.search) as never,
    hash: url.hash.slice(1) || undefined,
  };
}

// Steam's OpenID return_to is fixed and signed by the backend, so the return URL waits here (per tab).
const STEAM_RETURN_KEY = 'steam_return_url';

export function stashSteamReturnUrl(value: unknown): void {
  try {
    const safe = safeReturnUrl(value);
    if (safe) sessionStorage.setItem(STEAM_RETURN_KEY, safe);
    else sessionStorage.removeItem(STEAM_RETURN_KEY);
  } catch {
    // Storage unavailable: the callback falls back to its default page.
  }
}

/** Re-validated on read: storage is writable by any script on the origin. */
export function peekSteamReturnUrl(): string | undefined {
  try {
    return safeReturnUrl(sessionStorage.getItem(STEAM_RETURN_KEY));
  } catch {
    return undefined;
  }
}

export function clearSteamReturnUrl(): void {
  try {
    sessionStorage.removeItem(STEAM_RETURN_KEY);
  } catch {
    // Storage unavailable: nothing was stashed.
  }
}
