import { RefreshCw } from 'lucide-react';
import { Button } from './Button';
import { cn } from '@/lib/cn';

// Presentational: the caller supplies the reload action and the in-flight flag.
export function RefreshButton({
  onClick,
  busy = false,
  label = 'Refresh',
  className,
}: {
  onClick: () => void;
  busy?: boolean;
  label?: string;
  className?: string;
}) {
  return (
    <Button
      onClick={onClick}
      disabled={busy}
      aria-label={label}
      title={label}
      className={className}
    >
      <RefreshCw className={cn(busy && 'animate-spin')} />
      {label}
    </Button>
  );
}
