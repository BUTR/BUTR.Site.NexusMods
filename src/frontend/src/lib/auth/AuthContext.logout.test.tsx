import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { render, screen, waitFor, act } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from './AuthContext';
import { getToken, setToken } from './token';

vi.mock('@tanstack/react-router', () => ({
  useNavigate: () => () => {},
}));

function Harness() {
  const { status, logout } = useAuth();
  return (
    <div>
      <button onClick={logout}>logout</button>
      <span data-testid="status">{status}</span>
    </div>
  );
}

function renderAuth() {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <AuthProvider>
        <Harness />
      </AuthProvider>
    </QueryClientProvider>,
  );
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });

describe('logout', () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
  });
  afterEach(() => vi.restoreAllMocks());

  it('revokes the token on the server, then ends the local session', async () => {
    setToken({ type: 'Bearer', value: 'tok-1' });
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/v1/app-user/profile'))
        return json({
          value: { userId: 'u1', name: 'user', isSuperAdmin: false, roles: [] },
          error: null,
        });
      return json({ value: null, error: null });
    });

    renderAuth();
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('authenticated'));

    await act(async () => {
      await userEvent.click(screen.getByText('logout'));
    });

    const logoutCall = fetchMock.mock.calls.find(([input]) =>
      String(input).endsWith('/api/v1/authentication/logout'),
    );
    expect(logoutCall).toBeDefined();
    const init = logoutCall![1]!;
    expect(init.method).toBe('POST');
    expect(new Headers(init.headers).get('Authorization')).toBe('Bearer tok-1');
    expect(screen.getByTestId('status').textContent).toBe('anonymous');
    expect(getToken()).toBeNull();
  });

  it('still signs out locally when the server call fails', async () => {
    setToken({ type: 'Bearer', value: 'tok-2' });
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = String(input);
      if (url.endsWith('/api/v1/app-user/profile'))
        return json({
          value: { userId: 'u1', name: 'user', isSuperAdmin: false, roles: [] },
          error: null,
        });
      throw new TypeError('network down');
    });

    renderAuth();
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('authenticated'));

    await act(async () => {
      await userEvent.click(screen.getByText('logout'));
    });

    expect(screen.getByTestId('status').textContent).toBe('anonymous');
    expect(getToken()).toBeNull();
  });
});
