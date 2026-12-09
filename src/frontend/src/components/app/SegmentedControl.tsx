import { cn } from '@/lib/cn';

interface Segment<T extends string> {
  value: T;
  label: string;
}

export function SegmentedControl<T extends string>({
  segments,
  value,
  onChange,
  className,
}: {
  segments: readonly Segment<T>[];
  value: T;
  onChange: (value: T) => void;
  className?: string;
}) {
  return (
    <div className={cn('inline-flex h-8 items-center gap-1 rounded-input bg-seg p-1', className)}>
      {segments.map((seg) => {
        const active = seg.value === value;
        return (
          <button
            key={seg.value}
            type="button"
            aria-pressed={active}
            onClick={() => onChange(seg.value)}
            className={cn(
              'inline-flex h-6 items-center gap-1.5 rounded-[4px] px-3 text-[13px] font-medium transition-colors',
              active ? 'bg-sf text-tx1 shadow-seg' : 'text-tx3 hover:text-tx1',
            )}
          >
            {seg.label}
          </button>
        );
      })}
    </div>
  );
}
