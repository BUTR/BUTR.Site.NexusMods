import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import {
  apiErrorMessage,
  apiFetch,
  ApiError,
  buildUrl,
  setTokenRefreshedHandler,
  setUnauthorizedHandler,
} from './http';
import { clearToken, getToken, setToken } from '@/lib/auth/token';
import { getTenantHeader, setTenantId } from '@/lib/tenant';

const fetchMock = vi.fn<typeof fetch>();

function respond(status: number, headers: Record<string, string> = {}) {
  return new Response(JSON.stringify({ value: null, error: null }), { status, headers });
}

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock);
  fetchMock.mockReset();
  localStorage.clear();
  setToken({ type: 'Bearer', value: 'old' });
});

afterEach(() => {
  vi.unstubAllGlobals();
  setUnauthorizedHandler(() => {});
  setTokenRefreshedHandler(() => {});
});

describe('Authentication-Refresh', () => {
  it('stores the re-minted token and reports it', async () => {
    const refreshed = vi.fn();
    setTokenRefreshedHandler(refreshed);
    fetchMock.mockResolvedValue(respond(200, { 'Authentication-Refresh': 'Bearer new' }));

    await apiFetch('/api/v1/x');

    expect(getToken()?.value).toBe('new');
    expect(refreshed).toHaveBeenCalledOnce();
  });

  // A request still in flight at logout must not sign the user back in.
  it('is ignored once the session that sent the request has ended', async () => {
    const refreshed = vi.fn();
    setTokenRefreshedHandler(refreshed);
    fetchMock.mockImplementation(async () => {
      clearToken();
      return respond(200, { 'Authentication-Refresh': 'Bearer new' });
    });

    await apiFetch('/api/v1/x');

    expect(getToken()).toBeNull();
    expect(refreshed).not.toHaveBeenCalled();
  });
});

describe('401', () => {
  it('ends the session that sent the request', async () => {
    const unauthorized = vi.fn();
    setUnauthorizedHandler(unauthorized);
    fetchMock.mockResolvedValue(respond(401));

    await expect(apiFetch('/api/v1/x')).rejects.toBeInstanceOf(ApiError);

    expect(getToken()).toBeNull();
    expect(unauthorized).toHaveBeenCalledOnce();
  });

  it('leaves a newer session alone', async () => {
    const unauthorized = vi.fn();
    setUnauthorizedHandler(unauthorized);
    fetchMock.mockImplementation(async () => {
      setToken({ type: 'Bearer', value: 'signed-in-again' });
      return respond(401);
    });

    await expect(apiFetch('/api/v1/x')).rejects.toBeInstanceOf(ApiError);

    expect(getToken()?.value).toBe('signed-in-again');
    expect(unauthorized).not.toHaveBeenCalled();
  });
});

describe('Tenant header', () => {
  // Another tab writing storage must not change what this tab sends.
  it('follows this tab, not storage', async () => {
    setTenantId(2);
    localStorage.setItem('tenant', '4');
    fetchMock.mockResolvedValue(respond(200));

    await apiFetch('/api/v1/x');

    const headers = new Headers(fetchMock.mock.calls[0][1]?.headers);
    expect(headers.get('Tenant')).toBe('2');
    expect(getTenantHeader()).toBe('2');
  });
});

describe('no response', () => {
  it('is an ApiError with status 0 that reads as unreachable', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

    const error = await apiFetch('/api/v1/x').catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(0);
    expect(apiErrorMessage(error)).toBe('Can’t reach the server.');
    expect(getToken()?.value).toBe('old');
  });

  it('leaves a cancelled request as an AbortError', async () => {
    fetchMock.mockRejectedValue(new DOMException('aborted', 'AbortError'));

    await expect(apiFetch('/api/v1/x')).rejects.toHaveProperty('name', 'AbortError');
  });
});

describe('apiErrorMessage', () => {
  it('prefers the server reason', () => {
    expect(apiErrorMessage(new ApiError(403, { error: { detail: 'Not your mod.' } }))).toBe(
      'Not your mod.',
    );
  });

  it('names a bare 403 as a permission refusal', () => {
    expect(apiErrorMessage(new ApiError(403, undefined), 'Could not save.')).toBe(
      'You don’t have permission to do that.',
    );
  });
});

describe('buildUrl', () => {
  it('drops filters and sorts sent as null', () => {
    expect(buildUrl('/api/v1/x?filters=null&sorts=null&page=1&page-size=25')).toMatch(
      /\/api\/v1\/x\?page=1&page-size=25$/,
    );
    expect(buildUrl('/api/v1/x?filters=null')).toMatch(/\/api\/v1\/x$/);
  });

  it('keeps real filters and free-text values of "null"', () => {
    expect(buildUrl('/api/v1/x?filters=Name%40%3Dnull&sorts=-Date')).toMatch(
      /\?filters=Name%40%3Dnull&sorts=-Date$/,
    );
    expect(buildUrl('/api/v1/x?search=null&filters=null')).toMatch(/\?search=null$/);
  });
});

describe('429', () => {
  it('carries the Retry-After wait on the error', async () => {
    fetchMock.mockResolvedValue(respond(429, { 'Retry-After': '42' }));
    const error = await apiFetch('/api/v1/x').catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).retryAfter).toBe(42);
    expect(apiErrorMessage(error)).toBe('Too many requests. Try again in 42 seconds.');
  });
});
