import { Skeleton } from './Skeleton';

// Fallback while a lazy route's chunk loads (`defaultPendingComponent` in main.tsx); the screen's
// own skeleton cannot render before its chunk arrives.
export function RoutePending() {
  return (
    <div className="h-full" role="status" aria-label="Loading page" aria-busy>
      <div className="flex items-start justify-between gap-4 px-6 pb-2 pt-[18px]">
        <div>
          <Skeleton className="h-[22px] w-48" />
          <Skeleton className="mt-2 h-3 w-64" />
        </div>
        <Skeleton className="h-8 w-24 rounded-input" />
      </div>

      {/* Stat-tile row, matching the busier screens' layout. */}
      <div className="flex gap-3 px-6 pt-2">
        {Array.from({ length: 3 }, (_, i) => (
          <Skeleton key={i} className="h-[62px] flex-1 rounded-card" />
        ))}
      </div>

      <div className="mx-6 mb-4 mt-4 rounded-card border border-bd1 bg-sf">
        <div className="border-b border-bd2 px-4 py-3">
          <Skeleton className="h-3 w-40" />
        </div>
        <div className="px-4 py-2">
          {Array.from({ length: 8 }, (_, r) => (
            <div key={r} className="flex items-center gap-4 border-b border-bd2 py-3 last:border-0">
              {Array.from({ length: 5 }, (_, c) => (
                <Skeleton
                  key={c}
                  className="h-3.5 flex-1"
                  style={{ maxWidth: ['62%', '80%', '45%', '70%', '55%'][(r + c) % 5] }}
                />
              ))}
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
