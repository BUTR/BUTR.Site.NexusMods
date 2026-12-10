import { X } from 'lucide-react';
import { filterStyle, type FilterFamily } from './badgeTokens';
import { cn } from '@/lib/cn';

export function FilterPill({
  family,
  label,
  value,
  onClear,
  mono,
}: {
  family: FilterFamily;
  label?: string;
  value: string;
  onClear: () => void;
  mono?: boolean;
}) {
  return (
    <span
      style={filterStyle(family)}
      className="inline-flex items-center gap-1.5 rounded-pill border px-2.5 py-1 text-[12px]"
    >
      {label && <span className="opacity-70">{label}:</span>}
      <span className={cn(mono && 'font-mono')}>{value}</span>
      <button
        type="button"
        onClick={onClear}
        className="-mr-1 flex h-4 w-4 cursor-pointer items-center justify-center rounded-full opacity-70 transition-opacity hover:opacity-100"
        aria-label={`Clear ${label ?? 'filter'}`}
      >
        <X size={12} />
      </button>
    </span>
  );
}
