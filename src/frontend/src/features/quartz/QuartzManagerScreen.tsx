import { useMemo } from 'react';
import { useNavigate, useSearch } from '@tanstack/react-router';
import type { ColumnDef } from '@tanstack/react-table';
import {
  useJobs,
  useJobHistory,
  useJobMutations,
  useExecutingRuns,
  useRunningExecutions,
  type QuartzJob,
  type QuartzExecution,
  type JobState,
  type ExecutionStatus,
} from '@/features/quartz/api';
import { humanizeCron } from '@/features/quartz/cron';
import { STATUS_TOKEN, prettify } from '@/features/quartz/format';
import { formatElapsed, useNow } from '@/features/quartz/elapsed';
import { PAGE_SIZES, STATUSES, type QuartzSearch } from '@/features/quartz/urlState';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle } from '@/components/app/Card';
import { Badge } from '@/components/app/Badge';
import { Button } from '@/components/app/Button';
import { RefreshButton } from '@/components/app/RefreshButton';
import { DataGrid } from '@/components/app/DataGrid';
import { Pager } from '@/components/app/Pager';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { useToast } from '@/components/app/toast';

// Badge tint per job state: running=green, idle=grey, paused=amber.
const STATE_TOKEN: Record<JobState, string> = {
  Running: 'running',
  Idle: 'idle',
  Paused: 'paused',
};

const STATUS_SEGMENTS = [
  { value: 'All', label: 'All' },
  ...STATUSES.map((s) => ({ value: s, label: s })),
] as const;

export function QuartzManagerScreen() {
  const toast = useToast();
  const search = useSearch({ from: '/_app/quartz-manager' });
  const navigate = useNavigate({ from: '/quartz-manager' });
  const setSearch = (next: Partial<QuartzSearch>) =>
    void navigate({ search: (prev) => ({ ...prev, ...next }), replace: true });

  const page = search.page ?? 1;
  const pageSize = search.size ?? PAGE_SIZES[0];

  const executing = useExecutingRuns();
  const { jobs, query: jobsQuery } = useJobs();
  const { running, query: runningQuery } = useRunningExecutions(executing);
  const history = useJobHistory(
    { job: search.job, status: search.status, page, pageSize },
    executing,
  );
  const mutations = useJobMutations();
  const now = useNow(running.length > 0);

  const openExecution = (e: QuartzExecution) =>
    void navigate({ to: '/quartz-manager/executions/$logId', params: { logId: String(e.logId) } });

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
            <button
              type="button"
              className="text-left text-[13px] font-medium text-tx1 hover:underline"
              title="Show this job's executions"
              onClick={() => setSearch({ job: row.original.jobId, page: undefined })}
            >
              {prettify(row.original.jobId)}
            </button>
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

  const runningColumns = useMemo<ColumnDef<QuartzExecution, unknown>[]>(
    () => [
      {
        accessorKey: 'job',
        header: 'Job',
        cell: ({ getValue }) => (
          <span className="text-[13px] font-medium text-tx1">{prettify(getValue<string>())}</span>
        ),
      },
      {
        id: 'trigger',
        header: 'Trigger',
        cell: ({ row }) => (
          <span className="text-[13px] text-tx2">
            {row.original.manual ? 'Manual' : 'Scheduled'}
          </span>
        ),
      },
      {
        accessorKey: 'firedAt',
        header: 'Started',
        cell: ({ getValue }) => (
          <span className="whitespace-nowrap font-mono text-[13px] text-tx3">
            {getValue<string>()}
          </span>
        ),
      },
      {
        id: 'elapsed',
        header: 'Elapsed',
        cell: ({ row }) => (
          <span className="font-mono text-[13px] tabular-nums text-tx2">
            {formatElapsed(now - Date.parse(row.original.firedAtIso))}
          </span>
        ),
      },
      {
        id: 'open',
        header: '',
        cell: () => <span className="block text-right text-[13px] text-gold-tx">View log →</span>,
      },
    ],
    [now],
  );

  const historyColumns = useMemo<ColumnDef<QuartzExecution, unknown>[]>(
    () => [
      {
        accessorKey: 'job',
        header: 'Job',
        cell: ({ getValue }) => (
          <span className="text-[13px] text-tx1">{prettify(getValue<string>())}</span>
        ),
      },
      {
        accessorKey: 'firedAt',
        header: 'Fired at',
        cell: ({ getValue }) => (
          <span className="whitespace-nowrap font-mono text-[13px] text-tx3">
            {getValue<string>()}
          </span>
        ),
      },
      {
        id: 'trigger',
        header: 'Trigger',
        cell: ({ row }) => (
          <span className="text-[13px] text-tx3">
            {row.original.manual ? 'Manual' : 'Scheduled'}
          </span>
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
        accessorKey: 'status',
        header: 'Status',
        cell: ({ getValue }) => {
          const status = getValue<ExecutionStatus>();
          return <Badge tokenKey={STATUS_TOKEN[status]}>{status}</Badge>;
        },
      },
      {
        accessorKey: 'message',
        header: 'Message',
        cell: ({ getValue }) => (
          <span className="line-clamp-2 text-[13px] text-tx2">{getValue<string>()}</span>
        ),
      },
    ],
    [],
  );

  const jobNames = useMemo(() => jobs.map((j) => j.jobId), [jobs]);
  const from = history.total === 0 ? 0 : (page - 1) * pageSize + 1;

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
        {running.length > 0 && (
          <Card>
            <CardHeader
              actions={
                <RefreshButton
                  onClick={() => runningQuery.refetch()}
                  busy={runningQuery.isFetching}
                />
              }
            >
              <CardTitle>Running now · {running.length}</CardTitle>
            </CardHeader>
            <DataGrid
              columns={runningColumns}
              data={running}
              onRowClick={openExecution}
              rowClassName={() => 'cursor-pointer'}
            />
          </Card>
        )}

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
                onClick={() => history.query.refetch()}
                busy={history.query.isFetching}
              />
            }
          >
            <CardTitle>Executions</CardTitle>
          </CardHeader>
          <div className="flex flex-wrap items-center gap-2 border-b border-bd2 px-4 py-3">
            <select
              aria-label="Job"
              value={search.job ?? ''}
              onChange={(e) => setSearch({ job: e.target.value || undefined, page: undefined })}
              className="h-8 rounded-input border border-bd3 bg-sf px-2 text-[13px] text-tx2"
            >
              <option value="">All jobs</option>
              {/* A linked job that is no longer registered still shows as selected. */}
              {search.job && !jobNames.includes(search.job) && (
                <option value={search.job}>{prettify(search.job)}</option>
              )}
              {jobNames.map((name) => (
                <option key={name} value={name}>
                  {prettify(name)}
                </option>
              ))}
            </select>
            <SegmentedControl
              segments={STATUS_SEGMENTS}
              value={search.status ?? 'All'}
              onChange={(v) =>
                setSearch({
                  status: v === 'All' ? undefined : (v as ExecutionStatus),
                  page: undefined,
                })
              }
            />
            {(search.job || search.status) && (
              <Button
                variant="secondary"
                onClick={() => setSearch({ job: undefined, status: undefined, page: undefined })}
              >
                Clear filters
              </Button>
            )}
          </div>
          <DataGrid
            columns={historyColumns}
            data={history.executions}
            loading={history.query.isLoading}
            error={history.query.error}
            onRetry={() => void history.query.refetch()}
            onRowClick={openExecution}
            rowClassName={() => 'cursor-pointer'}
            empty={search.job || search.status ? 'No executions match.' : 'No executions yet.'}
          />
          <div className="border-t border-bd2">
            <Pager
              page={Math.min(page, history.pageCount)}
              pageCount={history.pageCount}
              pageSize={pageSize}
              pageSizes={PAGE_SIZES}
              rangeLabel={`${from}–${Math.min(page * pageSize, history.total)} of ${history.total.toLocaleString()}`}
              onPage={(p) => setSearch({ page: p === 1 ? undefined : p })}
              onPageSize={(s) =>
                setSearch({ size: s === PAGE_SIZES[0] ? undefined : s, page: undefined })
              }
            />
          </div>
        </Card>
      </div>
    </div>
  );
}
