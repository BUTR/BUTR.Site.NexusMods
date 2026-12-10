import { useState } from 'react';
import { useNavigate } from '@tanstack/react-router';
import { useAuth } from '@/lib/auth/AuthContext';
import { useTopExceptions, STAT_COLORS, type ExceptionRange } from '@/features/statistics/api';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardBody } from '@/components/app/Card';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { DonutChart, type DonutSegment } from '@/components/app/charts/DonutChart';

const RANGES: { value: ExceptionRange; label: string }[] = [
  { value: '30d', label: 'Last 30 days' },
  { value: '90d', label: 'Last 90 days' },
  { value: 'all', label: 'All time' },
];

function stripSystem(name: string): string {
  return name.startsWith('System.') ? name.slice('System.'.length) : name;
}

export function ExceptionTypesScreen() {
  const { tenantId } = useAuth();
  const navigate = useNavigate();
  const [range, setRange] = useState<ExceptionRange>('30d');

  // Reset the range when the tenant changes (adjust-state-during-render).
  const [loadedTenant, setLoadedTenant] = useState(tenantId);
  if (tenantId !== loadedTenant) {
    setLoadedTenant(tenantId);
    setRange('30d');
  }

  const { distribution, query } = useTopExceptions(range);

  const selectException = (name: string) => {
    if (name === 'Other') return;
    // Exact type filter, not free text `q`, which would substring-match the whole exception body.
    void navigate({ to: '/crash-reports', search: { exceptionType: name } });
  };

  const segments: DonutSegment[] = distribution.rows.map(([name, pct], i) => ({
    label: stripSystem(name),
    value: pct,
    color: STAT_COLORS[i % STAT_COLORS.length],
    onClick: name === 'Other' ? undefined : () => selectException(name),
  }));

  return (
    <div className="pb-6">
      <PageHeader
        title="Top Exception Types"
        subtitle="Distribution of crash report exceptions for the active game"
      />

      <div className="px-6 py-2">
        <SegmentedControl segments={RANGES} value={range} onChange={setRange} />
      </div>

      <div className="px-6 py-2">
        <Card>
          <CardBody className="flex flex-col items-center gap-8 md:flex-row md:items-center">
            {distribution.rows.length === 0 ? (
              <p className="w-full py-10 text-center text-[13px] text-tx3">
                {query.isFetching ? 'Loading…' : 'No crash reports in this range.'}
              </p>
            ) : (
              <>
                <div className="shrink-0">
                  <DonutChart
                    segments={segments}
                    total={distribution.total}
                    centerLabel="crashes"
                    size={220}
                  />
                </div>

                <ul className="flex-1 space-y-1">
                  {distribution.rows.map(([name, pct, count], i) => {
                    const label = stripSystem(name);
                    const isOther = name === 'Other';
                    return (
                      <li key={name}>
                        <button
                          type="button"
                          disabled={isOther}
                          onClick={() => selectException(name)}
                          className={
                            'flex w-full items-center gap-3 rounded-input px-2 py-1.5 text-left text-[13px] transition-colors ' +
                            (isOther
                              ? 'cursor-default'
                              : 'hover:bg-hl focus:bg-hl focus:outline-none')
                          }
                        >
                          <span
                            className="h-3 w-3 shrink-0 rounded-[4px]"
                            style={{ background: STAT_COLORS[i % STAT_COLORS.length] }}
                          />
                          <span className="flex-1 truncate text-tx1">{label}</span>
                          <span className="w-12 text-right font-mono font-medium tabular-nums text-tx1">
                            {pct}%
                          </span>
                          <span className="w-20 text-right font-mono text-tx3">
                            {count.toLocaleString()}
                          </span>
                        </button>
                      </li>
                    );
                  })}
                </ul>
              </>
            )}
          </CardBody>
        </Card>
      </div>
    </div>
  );
}
