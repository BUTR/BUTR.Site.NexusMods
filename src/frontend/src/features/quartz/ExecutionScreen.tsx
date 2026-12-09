import { Link, useParams } from '@tanstack/react-router';
import { useExecution, useExecutionLog } from '@/features/quartz/api';
import { formatElapsed, useNow } from '@/features/quartz/elapsed';
import { LogViewer } from '@/features/quartz/LogViewer';
import { STATUS_TOKEN, prettify } from '@/features/quartz/format';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle } from '@/components/app/Card';
import { Badge } from '@/components/app/Badge';
import { RoutePending } from '@/components/app/RoutePending';
import { apiErrorMessage } from '@/api/http';

function Fact({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-[12px] text-tx4">{label}</dt>
      <dd className="mt-0.5 text-[13px] text-tx1">{children}</dd>
    </div>
  );
}

export function ExecutionScreen() {
  const { logId } = useParams({ from: '/_app/quartz-manager_/executions/$logId' });
  const id = Number(logId);
  const { query, execution } = useExecution(id);
  const log = useExecutionLog(id);
  const running = execution?.status === 'Running';
  const now = useNow(running);

  const back = (
    <Link
      to="/quartz-manager"
      search={execution ? { job: execution.job } : {}}
      className="text-[13px] text-tx3 hover:text-tx1"
    >
      ← Quartz.NET Manager
    </Link>
  );

  if (!execution) {
    return (
      <div className="pb-6">
        <div className="px-6 pt-4">{back}</div>
        {query.isLoading ? (
          <RoutePending />
        ) : (
          <p className="px-6 py-6 text-[13px] text-tx3">
            {query.error
              ? apiErrorMessage(query.error, 'Execution not found.')
              : 'Execution not found.'}
          </p>
        )}
      </div>
    );
  }

  return (
    <div className="pb-6">
      <div className="px-6 pt-4">{back}</div>
      <PageHeader
        title={prettify(execution.job)}
        subtitle={
          <span className="inline-flex items-center gap-2">
            <Badge tokenKey={STATUS_TOKEN[execution.status]}>{execution.status}</Badge>
            <span className="font-mono text-[12px] text-tx3">run {execution.runInstanceId}</span>
          </span>
        }
      />

      <div className="space-y-3 px-6 py-2">
        <Card>
          <dl className="grid grid-cols-2 gap-4 p-4 sm:grid-cols-4">
            <Fact label="Trigger">{execution.manual ? 'Manual' : 'Scheduled'}</Fact>
            <Fact label="Started">
              <span className="font-mono">{execution.firedAt}</span>
            </Fact>
            <Fact label={running ? 'Elapsed' : 'Duration'}>
              <span className="font-mono tabular-nums">
                {running
                  ? formatElapsed(now - Date.parse(execution.firedAtIso))
                  : execution.duration}
              </span>
            </Fact>
            <Fact label="Retries">{execution.retryCount}</Fact>
          </dl>
          {execution.message && (
            <div className="border-t border-bd2 px-4 py-3">
              <div className="text-[12px] text-tx4">
                {execution.status === 'Failed' ? 'Error' : 'Result'}
              </div>
              <p
                className={
                  execution.status === 'Failed'
                    ? 'mt-0.5 text-[13px] text-danger'
                    : 'mt-0.5 text-[13px] text-tx1'
                }
              >
                {execution.message}
              </p>
            </div>
          )}
          {execution.status === 'Interrupted' && (
            <p className="border-t border-bd2 px-4 py-3 text-[13px] text-tx2">
              This run never finished: the server running it stopped.
            </p>
          )}
          {execution.stackTrace && (
            <details className="border-t border-bd2 px-4 py-3">
              <summary className="cursor-pointer text-[13px] text-tx2">Stack trace</summary>
              <pre className="mt-2 max-h-80 overflow-auto whitespace-pre-wrap font-mono text-[12px] text-tx2">
                {execution.stackTrace}
              </pre>
            </details>
          )}
        </Card>

        <Card>
          <CardHeader
            actions={log.isLive && running ? <Badge tokenKey="byapi">Live</Badge> : undefined}
          >
            <CardTitle>Log</CardTitle>
          </CardHeader>
          {log.error !== null && (
            <p className="border-b border-bd2 px-4 py-2 text-[13px] text-danger">
              {apiErrorMessage(log.error, 'Could not load the log.')}
            </p>
          )}
          <LogViewer
            lines={log.lines}
            isLive={log.isLive && running}
            isTruncated={log.isTruncated}
            empty={
              running
                ? 'Waiting for output…'
                : 'No log was kept for this run. Runs from before logs were captured, and interrupted runs, have none.'
            }
          />
        </Card>
      </div>
    </div>
  );
}
