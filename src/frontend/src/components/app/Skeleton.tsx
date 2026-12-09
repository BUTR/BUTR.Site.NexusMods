import type { CSSProperties } from 'react';
import { cn } from '@/lib/cn';

// The gradient sweeps left to right (the `shimmer` keyframe) so the block reads as loading.
export function Skeleton({ className, style }: { className?: string; style?: CSSProperties }) {
  return (
    <span
      aria-hidden
      style={style}
      className={cn(
        'block rounded-sm bg-[linear-gradient(90deg,var(--sf2)_25%,var(--hl)_50%,var(--sf2)_75%)] bg-size-[200%_100%] animate-shimmer',
        className,
      )}
    />
  );
}
