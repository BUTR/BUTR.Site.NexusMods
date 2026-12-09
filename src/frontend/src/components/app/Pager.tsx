import { ChevronLeft, ChevronRight } from 'lucide-react';
import { cn } from '@/lib/cn';

export function Pager({
  page,
  pageCount,
  pageSize,
  pageSizes = [25, 50, 100],
  rangeLabel,
  onPage,
  onPageSize,
}: {
  page: number; // 1-based
  pageCount: number;
  pageSize: number;
  pageSizes?: number[];
  rangeLabel?: string;
  onPage: (page: number) => void;
  onPageSize: (size: number) => void;
}) {
  const pages = pageWindow(page, pageCount);
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 text-[13px] text-tx3">
      {rangeLabel && <span className="tabular-nums">{rangeLabel}</span>}
      <div className="flex items-center gap-1">
        <PagerButton label="Previous page" disabled={page <= 1} onClick={() => onPage(page - 1)}>
          <ChevronLeft />
        </PagerButton>
        {pages.map((p, i) =>
          p === '…' ? (
            <span key={`gap-${i}`} className="px-1.5 text-tx4">
              …
            </span>
          ) : (
            <PagerButton key={p} active={p === page} onClick={() => onPage(p)}>
              {p.toLocaleString()}
            </PagerButton>
          ),
        )}
        <PagerButton
          label="Next page"
          disabled={page >= pageCount}
          onClick={() => onPage(page + 1)}
        >
          <ChevronRight />
        </PagerButton>
      </div>
      <select
        aria-label="Rows per page"
        value={pageSize}
        onChange={(e) => onPageSize(Number(e.target.value))}
        className="h-8 rounded-input border border-bd3 bg-sf px-2 text-[13px] text-tx2"
      >
        {pageSizes.map((s) => (
          <option key={s} value={s}>
            {s} / page
          </option>
        ))}
      </select>
    </div>
  );
}

function PagerButton({
  children,
  active,
  disabled,
  label,
  onClick,
}: {
  children: React.ReactNode;
  active?: boolean;
  label?: string;
  disabled?: boolean;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={onClick}
      aria-label={label}
      aria-current={active ? 'page' : undefined}
      className={cn(
        'inline-flex h-7 min-w-7 items-center justify-center rounded-[6px] px-2 tabular-nums transition-colors disabled:opacity-40',
        active ? 'bg-gold font-medium text-gold-on' : 'hover:bg-hl hover:text-tx1',
      )}
    >
      {children}
    </button>
  );
}

// Windowed page list with ellipses: 1 ... p-1 p p+1 ... N.
function pageWindow(page: number, count: number): (number | '…')[] {
  if (count <= 7) return Array.from({ length: count }, (_, i) => i + 1);
  const out: (number | '…')[] = [1];
  const start = Math.max(2, page - 1);
  const end = Math.min(count - 1, page + 1);
  if (start > 2) out.push('…');
  for (let p = start; p <= end; p++) out.push(p);
  if (end < count - 1) out.push('…');
  out.push(count);
  return out;
}
