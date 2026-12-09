import { useEffect, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useQuartzJobs,
  useQuartzPauseJob,
  useQuartzResumeJob,
  useQuartzAddTrigger,
  useQuartzExecuting,
} from '@/api/generated/quartz/quartz';
import {
  useQuartzJobPaginated,
  useQuartzJobExecution,
  quartzJobOutput,
} from '@/api/generated/quartz-job/quartz-job';
import type { QuartzJobModel } from '@/api/generated/model/quartzJobModel';
import type { QuartzExecutionLogEntity } from '@/api/generated/model/quartzExecutionLogEntity';
import type { PagingOfQuartzExecutionLogEntity } from '@/api/generated/model/pagingOfQuartzExecutionLogEntity';
import type { QuartzJobOutputModel } from '@/api/generated/model/quartzJobOutputModel';
import type { QuartzExecutionStatus } from '@/api/generated/model/quartzExecutionStatus';
import { unwrap } from '@/api/http';
import { isAuthRefusal } from '@/api/retry';
import { formatUtc } from '@/api/adapters';

export type JobState = 'Running' | 'Idle' | 'Paused';
export type ExecutionStatus = QuartzExecutionStatus;

export interface QuartzJob {
  jobId: string;
  klass: string;
  cron: string;
  lastRun: string;
  state: JobState;
}

export interface QuartzExecution {
  logId: number;
  runInstanceId: string;
  job: string;
  manual: boolean;
  firedAt: string;
  firedAtIso: string;
  duration: string;
  status: ExecutionStatus;
  message: string;
  errorMessage: string | null;
  stackTrace: string | null;
  retryCount: number;
}

export interface LogLine {
  number: number;
  timestamp: string;
  level: string;
  category: string | null;
  message: string;
}

// A 401/403 will not turn into a 200 by itself, so the poll stops rather than hammering it.
const pollEvery = (ms: number) => (query: { state: { error: unknown } }) =>
  isAuthRefusal(query.state.error) ? false : ms;

// NodaTime emits hh:mm:ss.fffffff; the fraction is dropped ("00:00:05.1234567" becomes "00:00:05").
const formatDuration = (value: string): string => value.split('.')[0];

// The Quartz admin names its one-off triggers "Manual:{jobId}:{userId}:{guid}".
const isManualTrigger = (triggerName: string) => triggerName.startsWith('Manual:');

export function useJobs() {
  const query = useQuartzJobs({ query: { refetchInterval: pollEvery(15_000) } });
  const jobs: QuartzJob[] = (
    query.data ? (unwrap<QuartzJobModel[] | null>(query.data) ?? []) : []
  ).map((j) => ({
    jobId: j.jobId,
    klass: j.klass,
    cron: j.cron ?? 'manual',
    lastRun: j.lastRun ? formatUtc(String(j.lastRun)) : '—',
    state: (j.state as JobState) ?? 'Idle',
  }));
  return { query, jobs };
}

/** Run instance ids executing now; null until known, so unfinished rows are not called interrupted early. */
export function useExecutingRuns() {
  const query = useQuartzExecuting({ query: { refetchInterval: pollEvery(5_000) } });
  const ids = query.data ? (unwrap<string[] | null>(query.data) ?? []) : null;
  // Keyed on the contents so a poll with the same runs does not re-render every consumer.
  const key = ids?.join('\u0000');
  return useMemo(() => (ids ? new Set(ids) : null), [key]); // eslint-disable-line react-hooks/exhaustive-deps
}

export function toExecution(
  l: QuartzExecutionLogEntity,
  executing: Set<string> | null,
): QuartzExecution {
  // The row is inserted at job start with isSuccess = null and filled in on completion.
  const status: ExecutionStatus = l.isVetoed
    ? 'Failed'
    : l.isSuccess === true
      ? 'Succeeded'
      : l.isSuccess === false
        ? 'Failed'
        : executing === null || executing.has(l.runInstanceId)
          ? 'Running'
          : 'Interrupted';
  return {
    logId: Number(l.logId),
    runInstanceId: l.runInstanceId,
    job: l.jobName,
    manual: isManualTrigger(l.triggerName),
    firedAt: formatUtc(l.fireTimeUtc),
    firedAtIso: l.fireTimeUtc,
    duration: status === 'Running' || status === 'Interrupted' ? '—' : formatDuration(l.jobRunTime),
    status,
    message: (l.isSuccess ? l.result : (l.errorMessage ?? l.result)) ?? '',
    errorMessage: l.errorMessage ?? null,
    stackTrace: l.executionLogDetail?.errorStackTrace ?? null,
    retryCount: Number(l.retryCount),
  };
}

export interface HistoryFilter {
  job?: string;
  status?: ExecutionStatus;
  page: number;
  pageSize: number;
}

export function useJobHistory(filter: HistoryFilter, executing: Set<string> | null) {
  const query = useQuartzJobPaginated(
    {
      filters: filter.job ? `JobName==${filter.job}` : null,
      sorts: '-FireTimeUtc',
      status: filter.status,
      page: filter.page,
      'page-size': filter.pageSize,
    },
    // Polled so a running entry flips to Succeeded/Failed on its own.
    { query: { placeholderData: (prev) => prev, refetchInterval: pollEvery(10_000) } },
  );
  const paging = query.data ? unwrap<PagingOfQuartzExecutionLogEntity | null>(query.data) : null;
  const executions = (paging?.items ?? []).map((l) => toExecution(l, executing));
  const total = Number(paging?.metadata.totalCount ?? 0);
  const pageCount = Math.max(1, Number(paging?.metadata.totalPages ?? 1));
  return { query, executions, total, pageCount };
}

/** What is running now, newest first; few enough to fit one page. */
export function useRunningExecutions(executing: Set<string> | null) {
  const { query, executions } = useJobHistory(
    { status: 'Running', page: 1, pageSize: 50 },
    executing,
  );
  return { query, running: executions };
}

export function useExecution(logId: number) {
  const executing = useExecutingRuns();
  const query = useQuartzJobExecution(logId, {
    query: {
      // Polled until the run finishes, then left alone.
      refetchInterval: (q) => {
        const data = q.state.data ? unwrap<QuartzExecutionLogEntity | null>(q.state.data) : null;
        if (isAuthRefusal(q.state.error)) return false;
        return data && data.isSuccess == null && !data.isVetoed ? 3_000 : false;
      },
    },
  });
  const entity = query.data ? unwrap<QuartzExecutionLogEntity | null>(query.data) : null;
  const execution = entity ? toExecution(entity, executing) : null;
  return { query, execution };
}

/**
 * The run's log, read incrementally: each request asks for the lines after the last one held. While the run writes
 * its log the request repeats every second; once it is stored, one more read takes the rest.
 */
interface ExecutionLogState {
  logId: number;
  lines: LogLine[];
  isLive: boolean;
  isTruncated: boolean;
  error: unknown;
}

const emptyLog = (logId: number): ExecutionLogState => ({
  logId,
  lines: [],
  isLive: true,
  isTruncated: false,
  error: null,
});

export function useExecutionLog(logId: number) {
  // Kept per execution, so switching to another run starts from an empty log without resetting state in the effect.
  const [state, setState] = useState<ExecutionLogState>(() => emptyLog(logId));

  useEffect(() => {
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    let last = 0;
    const set = (change: Partial<ExecutionLogState>) =>
      setState((prev) => ({ ...(prev.logId === logId ? prev : emptyLog(logId)), ...change }));

    const read = async () => {
      try {
        const response = await quartzJobOutput(logId, { after: last });
        if (cancelled) return;
        const output = unwrap<QuartzJobOutputModel | null>(response);
        const batch: LogLine[] = (output?.lines ?? []).map((l) => ({
          number: Number(l.number),
          timestamp: l.timestamp,
          level: l.level,
          category: l.category ?? null,
          message: l.message,
        }));
        if (batch.length > 0) last = batch[batch.length - 1].number;
        // A full batch means more is waiting; a live run is asked again shortly.
        const more = batch.length >= 2_000;
        setState((prev) => {
          const base = prev.logId === logId ? prev : emptyLog(logId);
          return {
            ...base,
            lines: batch.length > 0 ? base.lines.concat(batch) : base.lines,
            isLive: more || (output?.isLive ?? false),
            isTruncated: output?.isTruncated ?? false,
            error: null,
          };
        });
        if (more) timer = setTimeout(read, 0);
        else if (output?.isLive) timer = setTimeout(read, 1_000);
      } catch (e) {
        if (cancelled) return;
        set({ error: e });
        if (!isAuthRefusal(e)) timer = setTimeout(read, 5_000);
      }
    };
    void read();

    return () => {
      cancelled = true;
      if (timer) clearTimeout(timer);
    };
  }, [logId]);

  const current = state.logId === logId ? state : emptyLog(logId);
  return {
    lines: current.lines,
    isLive: current.isLive,
    isTruncated: current.isTruncated,
    error: current.error,
  };
}

export function useJobMutations() {
  const queryClient = useQueryClient();
  const invalidate = () =>
    queryClient.invalidateQueries({
      predicate: (q) => String(q.queryKey[0]).startsWith('/api/v1/quartz'),
    });

  const triggerMut = useQuartzAddTrigger();
  const pauseMut = useQuartzPauseJob();
  const resumeMut = useQuartzResumeJob();

  const done = (onDone?: () => void) => ({ onSuccess: () => (invalidate(), onDone?.()) });

  return {
    trigger: (jobId: string, onDone?: () => void) =>
      triggerMut.mutate({ params: { 'job-id': jobId } }, done(onDone)),
    pause: (jobId: string, onDone?: () => void) =>
      pauseMut.mutate({ params: { 'job-id': jobId } }, done(onDone)),
    resume: (jobId: string, onDone?: () => void) =>
      resumeMut.mutate({ params: { 'job-id': jobId } }, done(onDone)),
  };
}
