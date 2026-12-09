import { useEffect, useState } from 'react';

function matchesNow(query: string, fallback: boolean): boolean {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return fallback;
  return window.matchMedia(query).matches;
}

// Only for cases where JS must agree with a CSS breakpoint on something CSS cannot express (e.g. a
// roving tabindex scoped to the rendered pane); purely visual behaviour belongs in utility classes.
export function useMediaQuery(query: string, fallback = false): boolean {
  const [matches, setMatches] = useState(() => matchesNow(query, fallback));

  useEffect(() => {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return;
    const mq = window.matchMedia(query);
    // Re-read on subscribe; the query may have changed since the initial render.
    // eslint-disable-next-line react-hooks/set-state-in-effect -- syncs with the external MediaQueryList
    setMatches(mq.matches);
    const handler = (e: MediaQueryListEvent) => setMatches(e.matches);
    mq.addEventListener('change', handler);
    return () => mq.removeEventListener('change', handler);
  }, [query]);

  return matches;
}
