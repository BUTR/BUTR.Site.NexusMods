import { useQueryClient } from '@tanstack/react-query';
import {
  useQuartzJobs,
  useQuartzPauseJob,
  useQuartzResumeJob,
  useQuartzAddTrigger,
} from '@/api/generated/quartz/quartz';
import { useQuartzJobPaginated } from '@/api/generated/quartz-job/quartz-job';
import type { QuartzJobModel } from '@/api/generated/model/quartzJobModel';
import type { PagingOfQuartzExecutionLogEntity } from '@/api/generated/model/pagingOfQuartzExecutionLogEntity';
import { unwrap } from '@/api/http';
import { isAuthRefusal } from '@/api/retry';
import { formatUtc } from '@/api/adapters';

export type JobState = 'Running' | 'Idle' | 'Paused';
export type JobResult = 'Succeeded' | 'Failed' | 'Running';

export interface QuartzJob {
  jobId: string;
  klass: string;
  cron: string;
  lastRun: string;
  state: JobState;
}

export interface QuartzHistoryEntry {
  job: string;
  firedAt: string;
  duration: string;
  result: JobResult;
  message: string;
}

// A 401/403 will not turn into a 200 by itself, so the poll stops rather than hammering it.
const pollUnlessRefused = (query: { state: { error: unknown } }) =>
  isAuthRefusal(query.state.error) ? false : 15_000;

// NodaTime emits hh:mm:ss.fffffff; the fraction is dropped ("00:00:05.1234567" becomes "00:00:05").
const formatDuration = (value: string): string => value.split('.')[0];

export function useJobs() {
  const query = useQuartzJobs({ query: { refetchInterval: pollUnlessRefused } });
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

export function useJobHistory(count = 30) {
  const query = useQuartzJobPaginated(
    { filters: null, sorts: '-FireTimeUtc', page: 1, 'page-size': count },
    // Polled like the Jobs grid so a running entry flips to Succeeded/Failed on its own.
    { query: { placeholderData: (prev) => prev, refetchInterval: pollUnlessRefused } },
  );
  const paging = query.data ? unwrap<PagingOfQuartzExecutionLogEntity | null>(query.data) : null;
  const history: QuartzHistoryEntry[] = (paging?.items ?? []).map((l) => {
    // The row is inserted at job start with isSuccess = null and filled in on completion, so null
    // (and not vetoed) means still running.
    const result: JobResult = l.isVetoed
      ? 'Failed'
      : l.isSuccess === true
        ? 'Succeeded'
        : l.isSuccess === false
          ? 'Failed'
          : 'Running';
    return {
      job: l.jobName,
      firedAt: formatUtc(l.fireTimeUtc),
      duration: result === 'Running' ? '—' : formatDuration(l.jobRunTime),
      result,
      message: (l.isSuccess ? l.result : (l.errorMessage ?? l.result)) ?? '',
    };
  });
  return { query, history };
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
