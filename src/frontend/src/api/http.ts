import { config } from '@/lib/config';
import { getToken, setToken, isDemo, clearToken } from '@/lib/auth/token';
import { getTenantHeader } from '@/lib/tenant';

export class ApiError extends Error {
  status: number;
  body: unknown;
  /** Seconds from a `Retry-After` header (429/503), when the server sent one. */
  retryAfter: number | null;

  constructor(status: number, body: unknown, retryAfter: number | null = null) {
    super(`API error ${status}`);
    this.name = 'ApiError';
    this.status = status;
    this.body = body;
    this.retryAfter = retryAfter;
  }
}

/** `Retry-After` is either delta-seconds or an HTTP date. */
export function parseRetryAfter(value: string | null, now = Date.now()): number | null {
  if (!value) return null;
  const trimmed = value.trim();
  if (/^\d+$/.test(trimmed)) return Number(trimmed);
  const at = Date.parse(trimmed);
  return Number.isNaN(at) ? null : Math.max(0, Math.ceil((at - now) / 1000));
}

export function isRateLimited(err: unknown): err is ApiError {
  return err instanceof ApiError && err.status === 429;
}

function formatWait(seconds: number): string {
  if (seconds < 60) return `${seconds} second${seconds === 1 ? '' : 's'}`;
  const minutes = Math.ceil(seconds / 60);
  return `${minutes} minute${minutes === 1 ? '' : 's'}`;
}

export function rateLimitMessage(err: ApiError): string {
  return err.retryAfter != null && err.retryAfter > 0
    ? `Too many requests. Try again in ${formatWait(err.retryAfter)}.`
    : 'Too many requests. Wait a moment and try again.';
}

// Registered by the auth provider at startup to avoid a circular import.
let onUnauthorized: (() => void) | null = null;
let onTokenRefreshed: (() => void) | null = null;
export function setUnauthorizedHandler(fn: () => void): void {
  onUnauthorized = fn;
}
export function setTokenRefreshedHandler(fn: () => void): void {
  onTokenRefreshed = fn;
}

// The generated client types `filters`/`sorts` as required `string | null` and writes null as the text "null".
// A Sieve expression is never that bare word, so those two are dropped; free-text parameters are left alone.
function dropNullSieveParams(path: string): string {
  const q = path.indexOf('?');
  if (q < 0) return path;
  const params = new URLSearchParams(path.slice(q + 1));
  let changed = false;
  for (const name of ['filters', 'sorts']) {
    if (params.get(name) === 'null') {
      params.delete(name);
      changed = true;
    }
  }
  if (!changed) return path;
  const query = params.toString();
  return query ? `${path.slice(0, q)}?${query}` : path.slice(0, q);
}

export function buildUrl(path: string): string {
  const cleaned = dropNullSieveParams(path);
  if (/^https?:\/\//.test(cleaned)) return cleaned;
  const base = config.backendEndpoint.replace(/\/$/, '');
  return `${base}${cleaned.startsWith('/') ? cleaned : `/${cleaned}`}`;
}

// Orval fetch mutator: resolves `{ status, data, headers }` on 2xx and throws ApiError otherwise.
// `data` is an ApiResultModel `{ value, error }` envelope; callers read `res.data.value`.
export const apiFetch = async <T>(path: string, init: RequestInit = {}): Promise<T> => {
  const token = getToken();

  // Demo mode has no backend; the local resolver answers so the generated hooks work offline. The env check is
  // inlined so a build without the demo drops the resolver and its fixtures.
  if ((import.meta.env.DEV || import.meta.env.VITE_ENABLE_DEMO === 'true') && isDemo(token)) {
    const { resolveDemoRequest } = await import('./demo');
    return {
      status: 200,
      data: resolveDemoRequest(path, init),
      headers: new Headers(),
    } as T;
  }

  const headers = new Headers(init.headers);
  headers.set('Tenant', getTenantHeader());
  if (token && !isDemo(token)) {
    headers.set('Authorization', `Bearer ${token.value}`);
  }
  if (init.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  let response: Response;
  try {
    response = await fetch(buildUrl(path), { ...init, headers });
  } catch (e) {
    // Status 0: no response at all (server down, offline, CORS). Cancellation stays an AbortError.
    if (e instanceof DOMException && e.name === 'AbortError') throw e;
    throw new ApiError(0, undefined);
  }

  // A response that outlived its session (logout, another sign-in) must not touch the current one.
  const sameSession = getToken()?.value === token?.value;

  // The backend re-mints the token when integrations or roles change; persist it for fresh claims.
  const refreshed = response.headers.get('Authentication-Refresh');
  if (refreshed?.startsWith('Bearer ') && token && sameSession) {
    setToken({ type: 'Bearer', value: refreshed.slice('Bearer '.length) });
    onTokenRefreshed?.();
  }

  const text = await response.text();
  const data = text ? safeJson(text) : undefined;

  if (response.status === 401) {
    if (sameSession) {
      clearToken();
      onUnauthorized?.();
    }
    throw new ApiError(401, data);
  }

  if (!response.ok) {
    throw new ApiError(response.status, data, parseRetryAfter(response.headers.get('Retry-After')));
  }

  return {
    status: response.status,
    data,
    headers: response.headers,
  } as T;
};

// apiFetch throws on non-2xx, so `data` is always the success envelope despite the generated union.
export function unwrap<T>(res: { data: unknown }): T {
  return (res.data as { value: T }).value;
}

// Domain failures arrive as a ProblemDetails-shaped `{ error: { title, detail } }` body.
export function apiErrorMessage(err: unknown, fallback = 'Request failed'): string {
  if (err instanceof ApiError) {
    if (err.status === 0) return 'Can’t reach the server.';
    const error = (err.body as { error?: { detail?: string; title?: string } } | undefined)?.error;
    // A throttle that explains itself (e.g. the daily confirmation-mail cap) beats the generic text.
    if (err.status === 429) return error?.detail || rateLimitMessage(err);
    // Authorization refusals come with an empty body.
    const bare = err.status === 403 ? 'You don’t have permission to do that.' : fallback;
    return error?.detail || error?.title || bare;
  }
  return err instanceof Error && err.message ? err.message : fallback;
}

function safeJson(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return text;
  }
}
