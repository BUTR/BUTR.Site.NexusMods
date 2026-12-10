import type { ExecutionStatus } from '@/features/quartz/api';

export interface QuartzSearch {
  job?: string;
  status?: ExecutionStatus;
  page?: number;
  size?: number;
}

export const STATUSES: readonly ExecutionStatus[] = [
  'Running',
  'Succeeded',
  'Failed',
  'Interrupted',
];
export const PAGE_SIZES = [25, 50, 100];

const positiveInt = (value: unknown): number | undefined => {
  const n = Number(value);
  return Number.isInteger(n) && n > 0 ? n : undefined;
};

// Unknown or malformed values are dropped, so a stale shared link still opens the page.
export function validateQuartzSearch(search: Record<string, unknown>): QuartzSearch {
  const status = STATUSES.find((s) => s === search.status);
  const size = positiveInt(search.size);
  return {
    job: typeof search.job === 'string' && search.job !== '' ? search.job : undefined,
    status,
    page: positiveInt(search.page),
    size: size !== undefined && PAGE_SIZES.includes(size) ? size : undefined,
  };
}
