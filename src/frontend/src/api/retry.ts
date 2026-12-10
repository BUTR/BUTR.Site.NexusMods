import { ApiError } from './http';

// A wait longer than this is reported to the user instead of retried behind a spinner.
const MAX_RATE_LIMIT_WAIT_S = 30;

/** Query retry policy: one retry for transient failures, none for answers that will not change. */
export function shouldRetryQuery(failureCount: number, error: unknown): boolean {
  if (failureCount >= 1) return false;
  if (!(error instanceof ApiError)) return true;
  if (error.status === 429)
    return error.retryAfter == null || error.retryAfter <= MAX_RATE_LIMIT_WAIT_S;
  // 408 is the only 4xx that a repeat can fix.
  if (error.status >= 400 && error.status < 500) return error.status === 408;
  return true;
}

export function queryRetryDelay(attempt: number, error: unknown): number {
  if (error instanceof ApiError && error.status === 429)
    return (error.retryAfter ?? Math.min(2 ** attempt * 2, MAX_RATE_LIMIT_WAIT_S)) * 1000;
  return Math.min(1000 * 2 ** attempt, 30_000);
}

/** True once a query has been refused for the current session; polling it again cannot succeed. */
export function isAuthRefusal(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 401 || error.status === 403);
}
