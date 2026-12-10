import { useEffect, useState, type ReactNode } from 'react';
import { useRouterState } from '@tanstack/react-router';
import { Sidebar } from './Sidebar';
import { TopProgressBar } from '@/components/app/TopProgressBar';
import { useMediaQuery } from '@/lib/useMediaQuery';

// Below this the expanded sidebar would leave the screen too little room, so it starts as an icon
// rail and opens as an overlay drawer instead of pushing the content.
const NARROW = '(max-width: 767px)';

// Each screen renders its own header inside main; there is no global top bar.
export function AppShell({ children }: { children: ReactNode }) {
  const narrow = useMediaQuery(NARROW);
  const [collapsedWide, setCollapsedWide] = useState(false);
  const [drawerOpen, setDrawerOpen] = useState(false);
  const pathname = useRouterState({ select: (s) => s.location.pathname });

  // A drawer left open would cover the page the user just navigated to.
  const [drawerPath, setDrawerPath] = useState(pathname);
  if (drawerPath !== pathname) {
    setDrawerPath(pathname);
    setDrawerOpen(false);
  }

  const overlay = narrow && drawerOpen;
  useEffect(() => {
    if (!overlay) return;
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setDrawerOpen(false);
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [overlay]);

  const collapsed = narrow ? !drawerOpen : collapsedWide;
  const toggle = () => (narrow ? setDrawerOpen((v) => !v) : setCollapsedWide((v) => !v));

  return (
    <div className="flex h-full overflow-hidden bg-bg text-tx1">
      <TopProgressBar />
      {/* Holds the rail's width while the drawer floats over the content. */}
      {overlay && <div aria-hidden className="w-16 shrink-0" />}
      <Sidebar collapsed={collapsed} onToggle={toggle} overlay={overlay} />
      {overlay && (
        <button
          type="button"
          aria-label="Close menu"
          tabIndex={-1}
          className="fixed inset-0 z-30 cursor-default bg-black/40"
          onClick={() => setDrawerOpen(false)}
        />
      )}
      <main className="min-w-0 flex-1 overflow-y-auto">{children}</main>
    </div>
  );
}
