import { useEffect, useRef, useState } from 'react';
import { useIsFetching, useIsMutating } from '@tanstack/react-query';
import { cn } from '@/lib/cn';

// Visibility is debounced on both edges: delayed so instant cache hits do not flash it, and held
// after settling so back-to-back fetches read as one continuous load.
export function TopProgressBar() {
  const inFlight = useIsFetching() + useIsMutating();
  const [visible, setVisible] = useState(false);
  const showTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const hideTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => {
    clearTimeout(showTimer.current);
    clearTimeout(hideTimer.current);
    if (inFlight > 0) {
      showTimer.current = setTimeout(() => setVisible(true), 120);
    } else {
      hideTimer.current = setTimeout(() => setVisible(false), 220);
    }
    return () => {
      clearTimeout(showTimer.current);
      clearTimeout(hideTimer.current);
    };
  }, [inFlight]);

  return (
    <div
      role="progressbar"
      aria-hidden={!visible}
      className={cn(
        'pointer-events-none fixed inset-x-0 top-0 z-100 h-0.5 overflow-hidden transition-opacity duration-200',
        visible ? 'opacity-100' : 'opacity-0',
      )}
    >
      {/* Indeterminate: request duration is unknown, so a segment slides across. */}
      <span className="block h-full w-1/2 rounded-full bg-gold animate-progress-slide" />
    </div>
  );
}
