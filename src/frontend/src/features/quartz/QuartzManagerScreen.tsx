import { useMemo } from 'react';
import type { ColumnDef } from '@tanstack/react-table';
import {
  useJobs,
  useJobHistory,
  useJobMutations,
  type QuartzJob,
  type QuartzHistoryEntry,
  type JobState,
  type JobResult,
} from '@/features/quartz/api';
import { humanizeCron } from '@/features/quartz/cron';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle } from '@/components/app/Card';
import { Badge } from '@/components/app/Badge';
import { Button } from '@/components/app/Button';
import { RefreshButton } from '@/components/app/RefreshButton';
import { DataGrid } from '@/components/app/DataGrid';
import { useToast } from '@/components/app/toast';

// Badge tint per job state: running=green, idle=grey, paused=amber.
const STATE_TOKEN: Record<JobState, string> = {
  Running: 'running',
  Idle: 'idle',
  Paused: 'paused',
};

// Badge tint per result: Succeeded=green, Failed=red, Running=blue.
const RESULT_TOKEN: Record<JobResult, string> = {
  Succeeded: 'byowner',
  Failed: 'failed',
  Running: 'byapi',
};

// "NexusModsModFileProcessorJob" becomes "NexusMods Mod File Processor Job".
const prettify = (klass: string) => klass.replace(/([a-z0-9])([A-Z])/g, '$1 $2');

export function QuartzManagerScreen() {
  const toast = useToast();

  const { jobs, query: jobsQuery } = useJobs();
  const { history, query: historyQuery } = useJobHistory();
  const mutations = useJobMutations();

  const triggerNow = (job: QuartzJob) =>
    mutations.trigger(job.jobId, () => toast.show(`${job.jobId} triggered.`, 'success'));

  const togglePause = (job: QuartzJob) => {
    if (job.state === 'Paused')
      mutations.resume(job.jobId, () => toast.show(`${job.jobId} resumed.`, 'info'));
    else mutations.pause(job.jobId, () => toast.show(`${job.jobId} paused.`, 'info'));
  };

  const jobColumns = useMemo<ColumnDef<QuartzJob, unknown>[]>(
    () => [
      {
        id: 'job',
        header: 'Job',
        cell: ({ row }) => (
          <div>
            <div className="text-[13px] font-medium text-tx1">{prettify(row.original.jobId)}</div>
            <div className="font-mono text-[12px] text-tx3">{row.original.klass}</div>
          </div>
        ),
      },
      {
        accessorKey: 'cron',
        header: 'Schedule',
        cell: ({ getValue }) => {
          const cron = getValue<string>();
          return (
            <span className="font-mono text-[13px] text-tx2" title={humanizeCron(cron)}>
              {cron}
            </span>
          );
        },
      },
      {
        accessorKey: 'lastRun',
        header: 'Last run',
        cell: ({ getValue }) => (
          <span className="whitespace-nowrap font-mono tabular-nums text-tx3">
            {getValue<string>()}
          </span>
        ),
      },
      {
        accessorKey: 'state',
        header: 'State',
        cell: ({ getValue }) => {
          const state = getValue<JobState>();
          return <Badge tokenKey={STATE_TOKEN[state]}>{state}</Badge>;
        },
      },
      {
        id: 'actions',
        header: '',
        cell: ({ row }) => (
          <div className="flex items-center justify-end gap-1.5">
            <Button onClick={() => triggerNow(row.original)}>Trigger now</Button>
            <Button
              variant={row.original.state === 'Paused' ? 'primary' : 'secondary'}
              onClick={() => togglePause(row.original)}
            >
              {row.original.state === 'Paused' ? 'Resume' : 'Pause'}
            </Button>
          </div>
        ),
      },
    ],
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [],
  );

  const historyColumns = useMemo<ColumnDef<QuartzHistoryEntry, unknown>[]>(
    () => [
      {
        accessorKey: 'job',
        header: 'Job',
        cell: ({ getValue }) => <span className="text-[13px] text-tx1">{getValue<string>()}</span>,
      },
      {
        accessorKey: 'firedAt',
        header: 'Fired at',
        cell: ({ getValue }) => (
          <span className="font-mono text-[13px] text-tx3">{getValue<string>()}</span>
        ),
      },
      {
        accessorKey: 'duration',
        header: 'Duration',
        cell: ({ getValue }) => (
          <span className="font-mono text-[13px] text-tx2">{getValue<string>()}</span>
        ),
      },
      {
        accessorKey: 'result',
        header: 'Result',
        cell: ({ getValue }) => {
          const result = getValue<JobResult>();
          return <Badge tokenKey={RESULT_TOKEN[result]}>{result}</Badge>;
        },
      },
      {
        accessorKey: 'message',
        header: 'Message',
        cell: ({ getValue }) => <span className="text-[13px] text-tx2">{getValue<string>()}</span>,
      },
    ],
    [],
  );

  return (
    <div className="pb-6">
      <PageHeader
        title="Quartz.NET Manager"
        subtitle={
          <span className="inline-flex items-center gap-2">
            Scheduled background jobs
            <Badge tokenKey="failed">Administrator only</Badge>
          </span>
        }
      />

      <div className="space-y-3 px-6 py-2">
        <Card>
          <CardHeader
            actions={
              <RefreshButton onClick={() => jobsQuery.refetch()} busy={jobsQuery.isFetching} />
            }
          >
            <CardTitle>Jobs</CardTitle>
          </CardHeader>
          <DataGrid
            columns={jobColumns}
            data={jobs}
            loading={jobsQuery.isLoading}
            error={jobsQuery.error}
            onRetry={() => void jobsQuery.refetch()}
            empty="No jobs registered."
          />
        </Card>

        <Card>
          <CardHeader
            actions={
              <RefreshButton
                onClick={() => historyQuery.refetch()}
                busy={historyQuery.isFetching}
              />
            }
          >
            <CardTitle>Job history · last {history.length} executions</CardTitle>
          </CardHeader>
          <DataGrid
            columns={historyColumns}
            data={history}
            loading={historyQuery.isLoading}
            error={historyQuery.error}
            onRetry={() => void historyQuery.refetch()}
            empty="No executions yet."
          />
        </Card>
      </div>
    </div>
  );
}
