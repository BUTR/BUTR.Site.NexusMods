import { describe, it, expect, beforeEach, vi } from 'vitest';
import { render, screen, waitFor, act } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { AuthProvider, useAuth } from '@/lib/auth/AuthContext';
import { Sidebar } from './Sidebar';

// Router Link/navigate need a router; stub the pieces the shell uses.
vi.mock('@tanstack/react-router', () => ({
  Link: ({ children, to }: { children: ReactNode; to: string }) => <a href={to}>{children}</a>,
  useNavigate: () => () => {},
}));

function Harness() {
  const { demoLogin, status } = useAuth();
  return (
    <div>
      <button onClick={() => demoLogin()}>demo</button>
      <span data-testid="status">{status}</span>
      <Sidebar collapsed={false} onToggle={() => {}} />
    </div>
  );
}

function renderShell() {
  const qc = new QueryClient();
  return render(
    <QueryClientProvider client={qc}>
      <AuthProvider>
        <Harness />
      </AuthProvider>
    </QueryClientProvider>,
  );
}

describe('Sidebar + auth', () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
  });

  it('renders anonymous nav (Localization only), then the User demo nav without staff screens', async () => {
    renderShell();
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('anonymous'));

    expect(screen.getByText('Localization')).toBeInTheDocument();
    expect(screen.queryByText('Crash Reports')).not.toBeInTheDocument();
    expect(screen.getByText('Sign in')).toBeInTheDocument();

    // Demo login authenticates as the non-staff user "Pickysaurus": core nav appears, Moderation
    // and Administration screens do not.
    await act(async () => {
      await userEvent.click(screen.getByText('demo'));
    });
    expect(screen.getByTestId('status').textContent).toBe('authenticated');
    expect(screen.getByText('Crash Reports')).toBeInTheDocument();
    expect(screen.getByText('Pickysaurus')).toBeInTheDocument();
    expect(screen.queryByText('Role Manager')).not.toBeInTheDocument();
    expect(screen.queryByText('Link Manager')).not.toBeInTheDocument();
  });
});
