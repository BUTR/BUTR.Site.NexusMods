import { describe, it, expect } from 'vitest';
import { ApiError, apiErrorMessage, parseRetryAfter } from './http';
import { isAuthRefusal, queryRetryDelay, shouldRetryQuery } from './retry';

describe('shouldRetryQuery', () => {
  it.each([400, 401, 403, 404, 409, 422])('does not retry %i', (status) => {
    expect(shouldRetryQuery(0, new ApiError(status, undefined))).toBe(false);
  });

  it('retries a network failure, a 5xx and a 408 once', () => {
    for (const status of [0, 500, 503, 408]) {
      expect(shouldRetryQuery(0, new ApiError(status, undefined))).toBe(true);
      expect(shouldRetryQuery(1, new ApiError(status, undefined))).toBe(false);
    }
  });

  it('retries a 429 only when the wait is short', () => {
    expect(shouldRetryQuery(0, new ApiError(429, undefined, 5))).toBe(true);
    expect(shouldRetryQuery(0, new ApiError(429, undefined))).toBe(true);
    expect(shouldRetryQuery(0, new ApiError(429, undefined, 600))).toBe(false);
  });
});

describe('queryRetryDelay', () => {
  it('waits out Retry-After on a 429', () => {
    expect(queryRetryDelay(0, new ApiError(429, undefined, 7))).toBe(7000);
  });

  it('backs off otherwise', () => {
    expect(queryRetryDelay(0, new ApiError(503, undefined))).toBe(1000);
    expect(queryRetryDelay(1, new ApiError(503, undefined))).toBe(2000);
  });
});

describe('parseRetryAfter', () => {
  it('reads delta-seconds and HTTP dates', () => {
    expect(parseRetryAfter('12')).toBe(12);
    const now = Date.parse('2026-01-01T00:00:00Z');
    expect(parseRetryAfter('Thu, 01 Jan 2026 00:01:00 GMT', now)).toBe(60);
    expect(parseRetryAfter(null)).toBeNull();
    expect(parseRetryAfter('soon')).toBeNull();
  });
});

describe('rate-limit messages', () => {
  it('says the request was rate limited, with the wait when known', () => {
    expect(apiErrorMessage(new ApiError(429, undefined, 30))).toBe(
      'Too many requests. Try again in 30 seconds.',
    );
    expect(apiErrorMessage(new ApiError(429, undefined, 120))).toBe(
      'Too many requests. Try again in 2 minutes.',
    );
    expect(apiErrorMessage(new ApiError(429, undefined), 'Could not load this list.')).toBe(
      'Too many requests. Wait a moment and try again.',
    );
  });
});

describe('isAuthRefusal', () => {
  it('is true for 401 and 403 only', () => {
    expect(isAuthRefusal(new ApiError(401, undefined))).toBe(true);
    expect(isAuthRefusal(new ApiError(403, undefined))).toBe(true);
    expect(isAuthRefusal(new ApiError(500, undefined))).toBe(false);
    expect(isAuthRefusal(null)).toBe(false);
  });
});
