import { describe, expect, it } from 'vitest';
import type { QuartzExecutionLogEntity } from '@/api/generated/model/quartzExecutionLogEntity';
import { toExecution } from '@/features/quartz/api';
import { formatElapsed } from '@/features/quartz/elapsed';
import { validateQuartzSearch } from '@/features/quartz/urlState';
import { resolveDemoRequest } from '@/api/demo';

const row = (over: Partial<QuartzExecutionLogEntity>): QuartzExecutionLogEntity => ({
  tenantId: 1,
  logId: 7,
  runInstanceId: 'run-7',
  jobName: 'CrashReportProcessorJob',
  jobGroup: '1',
  triggerName: 'trigger-CrashReportProcessorJob-1',
  triggerGroup: '1',
  fireTimeUtc: '2026-12-09T10:00:00Z',
  jobRunTime: '00:00:05.1234567',
  scheduleFireTimeUtc: null,
  retryCount: 0,
  isSuccess: true,
  isException: false,
  isVetoed: null,
  errorMessage: null,
  result: 'Processed 3',
  returnCode: null,
  ...over,
});

describe('toExecution', () => {
  it('reads finished rows from their outcome', () => {
    expect(toExecution(row({}), new Set()).status).toBe('Succeeded');
    expect(toExecution(row({ isSuccess: false }), new Set()).status).toBe('Failed');
    expect(toExecution(row({ isVetoed: true, isSuccess: null }), new Set()).status).toBe('Failed');
  });

  it('calls an unfinished row running only while it is executing', () => {
    const unfinished = row({ isSuccess: null });
    expect(toExecution(unfinished, new Set(['run-7'])).status).toBe('Running');
    expect(toExecution(unfinished, new Set()).status).toBe('Interrupted');
    // Unknown until the executing runs load: not called interrupted early.
    expect(toExecution(unfinished, null).status).toBe('Running');
  });

  it('tells manual triggers from scheduled ones and trims the duration', () => {
    const manual = toExecution(row({ triggerName: 'Manual:X:31179975:abc' }), new Set());
    expect(manual.manual).toBe(true);
    expect(manual.duration).toBe('00:00:05');
    expect(toExecution(row({}), new Set()).manual).toBe(false);
  });
});

describe('validateQuartzSearch', () => {
  it('keeps known values and drops the rest', () => {
    expect(validateQuartzSearch({ job: 'X', status: 'Failed', page: '3', size: '50' })).toEqual({
      job: 'X',
      status: 'Failed',
      page: 3,
      size: 50,
    });
    expect(validateQuartzSearch({ job: '', status: 'Bogus', page: '-1', size: '7' })).toEqual({
      job: undefined,
      status: undefined,
      page: undefined,
      size: undefined,
    });
  });
});

describe('formatElapsed', () => {
  it('shows the two largest units', () => {
    expect(formatElapsed(45_000)).toBe('45s');
    expect(formatElapsed(185_000)).toBe('3m 05s');
    expect(formatElapsed(7_620_000)).toBe('2h 07m');
    expect(formatElapsed(-5)).toBe('0s');
  });
});

describe('demo Quartz executions', () => {
  const get = <T>(path: string) => resolveDemoRequest(path, { method: 'GET' }).value as T;

  it('filters by status and job, and serves a run with its log', () => {
    const running = get<{ items: Array<{ logId: number; runInstanceId: string }> }>(
      '/api/v1/quartz-job/paginated?status=Running&page=1&page-size=25',
    );
    expect(running.items).toHaveLength(1);
    expect(get<string[]>('/api/v1/quartz/Executing')).toEqual([running.items[0].runInstanceId]);

    const interrupted = get<{ items: unknown[] }>(
      '/api/v1/quartz-job/paginated?status=Interrupted&page=1&page-size=25',
    );
    expect(interrupted.items.length).toBeGreaterThan(0);

    const execution = get<{ jobName: string }>(`/api/v1/quartz-job/${running.items[0].logId}`);
    const byJob = get<{ items: Array<{ jobName: string }> }>(
      `/api/v1/quartz-job/paginated?filters=JobName==${execution.jobName}&page=1&page-size=25`,
    );
    expect(byJob.items.every((r) => r.jobName === execution.jobName)).toBe(true);

    const output = get<{ lines: Array<{ number: number }>; isLive: boolean }>(
      `/api/v1/quartz-job/${running.items[0].logId}/Output?after=1`,
    );
    expect(output.isLive).toBe(true);
    expect(output.lines[0].number).toBe(2);
  });
});
