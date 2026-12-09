import { describe, it, expect, beforeEach, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import type { ReactNode } from 'react';
import { AppLayout } from './AppLayout';

// Router state the guard reads: `matches` is what is rendered, `location` is what was requested.
const routerState = { location: { pathname: '/' }, matches: [{ pathname: '/' }] };
const navigate = vi.fn();
const auth = { status: 'anonymous', retry: () => {}, role: 'user', tenantId: 1 };

vi.mock('@tanstack/react-router', () => ({
  Outlet: () => <div data-testid="outlet" />,
  Link: ({ children }: { children: ReactNode }) => <a>{children}</a>,
  useNavigate: () => navigate,
  useRouterState: ({ select }: { select: (s: typeof routerState) => unknown }) =>
    select(routerState),
}));
vi.mock('@/lib/auth/AuthContext', () => ({ useAuth: () => auth }));
vi.mock('@/features/shell/AppShell', () => ({
  AppShell: ({ children }: { children: ReactNode }) => <div>{children}</div>,
}));

function at(rendered: string, requested: string) {
  routerState.matches = [{ pathname: rendered }];
  routerState.location = { pathname: requested };
}

describe('AppLayout sign-in guard', () => {
  beforeEach(() => {
    navigate.mockClear();
    auth.status = 'anonymous';
    auth.role = 'user';
  });

  it('sends a signed-out visitor of a protected page to login, keeping the page as returnUrl', () => {
    at('/crash-reports', '/crash-reports');
    render(<AppLayout />);
    expect(screen.queryByTestId('outlet')).toBeNull();
    expect(navigate).toHaveBeenCalledWith({
      to: '/login',
      search: { returnUrl: '/crash-reports' },
      replace: true,
    });
  });

  it('does not mount the protected page while the redirect to login is pending', () => {
    // Mid-redirect: the requested location is already /login, an anonymous path.
    at('/crash-reports', '/login');
    render(<AppLayout />);
    expect(screen.queryByTestId('outlet')).toBeNull();
    // ...and leaves that navigation (for example logout's plain /login) alone.
    expect(navigate).not.toHaveBeenCalled();
  });

  it('renders anonymous pages for a signed-out visitor', () => {
    at('/localization', '/localization');
    render(<AppLayout />);
    expect(screen.getByTestId('outlet')).toBeInTheDocument();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('renders protected pages once signed in', () => {
    auth.status = 'authenticated';
    at('/crash-reports', '/crash-reports');
    render(<AppLayout />);
    expect(screen.getByTestId('outlet')).toBeInTheDocument();
  });

  it('shows a not-available page instead of a staff screen the role does not allow', () => {
    auth.status = 'authenticated';
    at('/quartz-manager', '/quartz-manager');
    render(<AppLayout />);
    expect(screen.queryByTestId('outlet')).toBeNull();
    expect(screen.getByRole('heading', { name: 'Not available' })).toBeInTheDocument();
  });

  it('renders the staff screen for a role the nav shows it to', () => {
    auth.status = 'authenticated';
    auth.role = 'administrator';
    at('/quartz-manager', '/quartz-manager');
    render(<AppLayout />);
    expect(screen.getByTestId('outlet')).toBeInTheDocument();
  });
});
