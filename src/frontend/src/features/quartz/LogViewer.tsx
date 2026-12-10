import { useEffect, useMemo, useRef, useState } from 'react';
import type { LogLine } from '@/features/quartz/api';
import { TextInput } from '@/components/app/TextInput';
import { cn } from '@/lib/cn';

// Serilog level names, shortened the way its console output does.
const LEVEL: Record<string, { label: string; className: string }> = {
  Verbose: { label: 'VRB', className: 'text-tx4' },
  Debug: { label: 'DBG', className: 'text-tx4' },
  Information: { label: 'INF', className: 'text-tx3' },
  Warning: { label: 'WRN', className: 'text-warn' },
  Error: { label: 'ERR', className: 'text-danger' },
  Fatal: { label: 'FTL', className: 'text-danger' },
};

const time = (iso: string) => {
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? '' : d.toISOString().slice(11, 23);
};

export function LogViewer({
  lines,
  isLive,
  isTruncated,
  empty,
}: {
  lines: LogLine[];
  isLive: boolean;
  isTruncated: boolean;
  empty: string;
}) {
  const [filter, setFilter] = useState('');
  const [follow, setFollow] = useState(true);
  const [selected, setSelected] = useState<number | null>(null);
  const scroller = useRef<HTMLDivElement>(null);

  const shown = useMemo(() => {
    const needle = filter.trim().toLowerCase();
    if (needle === '') return lines;
    return lines.filter(
      (l) =>
        l.message.toLowerCase().includes(needle) ||
        (l.category?.toLowerCase().includes(needle) ?? false),
    );
  }, [lines, filter]);

  // New lines keep the view at the bottom until the reader scrolls away from it.
  useEffect(() => {
    const el = scroller.current;
    if (el && follow) el.scrollTop = el.scrollHeight;
  }, [shown.length, follow]);

  const onScroll = () => {
    const el = scroller.current;
    if (!el) return;
    const atBottom = el.scrollHeight - el.scrollTop - el.clientHeight < 24;
    if (atBottom !== follow) setFollow(atBottom);
  };

  return (
    <div>
      <div className="flex flex-wrap items-center gap-3 border-b border-bd2 px-4 py-2.5">
        <TextInput
          type="search"
          value={filter}
          onChange={(e) => setFilter(e.target.value)}
          placeholder="Filter lines…"
          aria-label="Filter log lines"
          className="w-64"
        />
        <span className="text-[12px] tabular-nums text-tx3">
          {filter.trim() === ''
            ? `${lines.length.toLocaleString()} lines`
            : `${shown.length.toLocaleString()} of ${lines.length.toLocaleString()} lines`}
        </span>
        {isTruncated && (
          <span className="text-[12px] text-warn">
            Log cut off: the run wrote more than is kept.
          </span>
        )}
        {isLive && (
          <label className="ml-auto inline-flex items-center gap-1.5 text-[12px] text-tx3">
            <input type="checkbox" checked={follow} onChange={(e) => setFollow(e.target.checked)} />
            Follow live output
          </label>
        )}
      </div>
      <div
        ref={scroller}
        onScroll={onScroll}
        className="max-h-[70vh] min-h-48 overflow-auto bg-sf2 py-2 font-mono text-[12px] leading-5"
      >
        {shown.length === 0 ? (
          <p className="px-4 py-6 font-sans text-[13px] text-tx3">
            {lines.length === 0 ? empty : 'No lines match the filter.'}
          </p>
        ) : (
          shown.map((l) => {
            const level = LEVEL[l.level] ?? {
              label: l.level.slice(0, 3).toUpperCase(),
              className: 'text-tx3',
            };
            return (
              <div
                key={l.number}
                className={cn(
                  'grid grid-cols-[4rem_7.5rem_2.5rem_1fr] gap-x-3 px-2 hover:bg-hl',
                  (l.level === 'Error' || l.level === 'Fatal') && 'bg-danger-bg',
                  selected === l.number && 'bg-goldsel',
                )}
              >
                <button
                  type="button"
                  onClick={() => setSelected(selected === l.number ? null : l.number)}
                  className="select-none text-right tabular-nums text-tx4 hover:text-tx2"
                  aria-label={`Line ${l.number}`}
                >
                  {l.number}
                </button>
                <span className="tabular-nums text-tx4" title={l.timestamp}>
                  {time(l.timestamp)}
                </span>
                <span className={level.className}>{level.label}</span>
                <span
                  className="whitespace-pre-wrap break-words text-tx1"
                  title={l.category ?? undefined}
                >
                  {l.message}
                </span>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
