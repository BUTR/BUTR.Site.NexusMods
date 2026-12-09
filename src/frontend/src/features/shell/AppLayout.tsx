import { useEffect } from 'react';
import { Link, Outlet, useNavigate, useRouterState } from '@tanstack/react-router';
import { AppShell } from '@/features/shell/AppShell';
import { useAuth } from '@/lib/auth/AuthContext';
import { ANON_PATHS, routeAllowed } from '@/features/shell/nav';
import { PageHeader } from '@/components/app/PageHeader';
import { tenantName } from '@/lib/tenant';
import { Spinner } from '@/components/app/Spinner';

export function AppLayout() {
  const { status, retry, role, tenantId } = useAuth();
  // Rendered, not requested: mid-redirect the requested pathname is already the anonymous '/login'.
  const pathname = useRouterState({
    select: (s) => s.matches.at(-1)?.pathname ?? s.location.pathname,
  });
  const renderedSearch = useRouterState({ select: (s) => s.resolvedLocation?.searchStr ?? '' });
  const requested = useRouterState({ select: (s) => s.location.pathname });
  const navigate = useNavigate();

  const isAnonPath = (p: string) => ANON_PATHS.some((anon) => p.startsWith(anon));
  const mustSignIn = status === 'anonymous' && !isAnonPath(pathname);
  // A navigation already headed to an anonymous page (logout's /login) is left alone.
  const mustRedirect = mustSignIn && !isAnonPath(requested);

  // <Navigate> re-fires on every render and loops against router transitions; an effect fires once
  // per state change.
  useEffect(() => {
    if (mustRedirect) {
      void navigate({
        to: '/login',
        search: { returnUrl: pathname + renderedSearch },
        replace: true,
      });
    }
  }, [mustRedirect, pathname, renderedSearch, navigate]);

  if (status === 'loading') {
    return (
      <AppShell>
        <div className="flex h-full items-center justify-center">
          <Spinner />
        </div>
      </AppShell>
    );
  }

  // Session intact but backend unreachable: show a retrying state instead of signing out.
  if (status === 'unavailable') {
    return (
      <AppShell>
        <div className="flex h-full flex-col items-center justify-center gap-3 text-center">
          <Spinner />
          <div className="text-[14px] font-medium text-tx1">Can’t reach the server</div>
          <div className="max-w-[360px] text-[13px] text-tx3">
            You’re still signed in. We’ll reconnect automatically as soon as the server is back.
          </div>
          <button
            type="button"
            onClick={retry}
            className="rounded-input border border-bd3 px-4 py-2 text-[13px] text-tx2 hover:bg-sf2"
          >
            Try again now
          </button>
        </div>
      </AppShell>
    );
  }

  if (mustSignIn) {
    return (
      <AppShell>
        <div className="flex h-full items-center justify-center">
          <Spinner />
        </div>
      </AppShell>
    );
  }

  // The screen is not mounted at all, so its queries (and Quartz's polling) never start.
  if (status === 'authenticated' && !routeAllowed(pathname, role, true)) {
    return (
      <AppShell>
        <PageHeader title="Not available" />
        <div className="px-6 text-[13px] text-tx2">
          <p>
            This page is for staff of {tenantName(tenantId)}, and your account does not have that
            role here.
          </p>
          <p className="mt-2">
            <Link to="/crash-reports" className="text-gold-tx">
              Go to Crash Reports
            </Link>
          </p>
        </div>
      </AppShell>
    );
  }

  return (
    <AppShell>
      <Outlet />
    </AppShell>
  );
}
