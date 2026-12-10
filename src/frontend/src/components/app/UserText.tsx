import type { ElementType } from 'react';
import { cn } from '@/lib/cn';

/**
 * User-entered text (names, labels, exception types). `<bdi>` isolates its direction so RTL
 * overrides inside it cannot reorder the surrounding UI; long unbroken values truncate with the
 * full text in the tooltip. Inside a flex row the parent needs `min-w-0` for truncation to apply.
 */
export function UserText({
  children,
  className,
  title,
  as: Tag = 'bdi',
}: {
  children: string;
  className?: string;
  /** Defaults to the text itself. Pass `null` to omit it (e.g. when a parent already has one). */
  title?: string | null;
  as?: ElementType;
}) {
  return (
    <Tag
      title={title === null ? undefined : (title ?? children)}
      className={cn('inline-block min-w-0 max-w-full truncate align-bottom', className)}
      // `<bdi>` isolates by default; a different tag needs it set explicitly.
      style={Tag === 'bdi' ? undefined : { unicodeBidi: 'isolate' }}
    >
      {children}
    </Tag>
  );
}
