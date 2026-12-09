import { useId, type ReactNode } from 'react';
import { TriangleExclamationPoint } from 'lucide-react';
import { Button } from './Button';
import { cn } from '@/lib/cn';

/**
 * Inline confirmation for a destructive action, shown in place under the row it acts on (the same
 * box Profile uses for Disconnect/Detach). Focus starts on Cancel; Escape cancels.
 */
export function ConfirmPanel({
  title,
  children,
  confirmLabel,
  onConfirm,
  onCancel,
  busy = false,
  className,
}: {
  title: ReactNode;
  children?: ReactNode;
  confirmLabel: string;
  onConfirm: () => void;
  onCancel: () => void;
  busy?: boolean;
  className?: string;
}) {
  const titleId = useId();
  return (
    <div
      role="alertdialog"
      aria-labelledby={titleId}
      onKeyDown={(e) => {
        if (e.key === 'Escape' && !busy) {
          e.stopPropagation();
          onCancel();
        }
      }}
      className={cn(
        'space-y-2 rounded-input border border-goldbd1 bg-(--b-pending-bg) px-3 py-2.5 text-[13px] text-(--b-pending-fg)',
        className,
      )}
    >
      <div id={titleId} className="flex min-w-0 items-center gap-1.5 font-medium">
        <TriangleExclamationPoint size={14} className="shrink-0" />
        <span className="min-w-0 break-words">{title}</span>
      </div>
      {children}
      <div className="flex flex-wrap items-center gap-2 pt-1">
        <Button variant="danger" disabled={busy} onClick={onConfirm}>
          {confirmLabel}
        </Button>
        <Button disabled={busy} onClick={onCancel} autoFocus>
          Cancel
        </Button>
      </div>
    </div>
  );
}
