import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { render, screen, waitFor, act } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from './AuthContext';
import { setToken } from './token';
import { STORAGE_KEYS } from '@/lib/storage';

vi.mock('@tanstack/react-router', () => ({
  useNavigate: () => () => {},
}));

function Harness() {
  const { status, profile } = useAuth();
  return (
    <div>
      <span data-testid="status">{status}</span>
      <span data-testid="email">{profile?.emailConfirmed ? 'verified' : 'unverified'}</span>
    </div>
  );
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });

const profile = (emailConfirmed: boolean) => ({
  value: { userId: 'u1', name: 'user', isSuperAdmin: false, roles: [], emailConfirmed },
  error: null,
});

// What another tab's write looks like to this one: storage already changed, then the event.
function otherTabWrites(newValue: string | null) {
  if (newValue === null) localStorage.removeItem(STORAGE_KEYS.token);
  else localStorage.setItem(STORAGE_KEYS.token, newValue);
  window.dispatchEvent(
    new StorageEvent('storage', { key: STORAGE_KEYS.token, newValue, storageArea: localStorage }),
  );
}

describe('cross-tab session', () => {
  let confirmed = false;

  beforeEach(() => {
    localStorage.clear();
    confirmed = false;
    setToken({ type: 'Bearer', value: 'tok-1' });
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) =>
      String(input).endsWith('/api/v1/app-user/profile')
        ? json(profile(confirmed))
        : json({ value: null, error: null }),
    );
  });
  afterEach(() => vi.restoreAllMocks());

  function renderAuth() {
    return render(
      <QueryClientProvider client={new QueryClient()}>
        <AuthProvider>
          <Harness />
        </AuthProvider>
      </QueryClientProvider>,
    );
  }

  it('signs this tab out when another tab signs out', async () => {
    renderAuth();
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('authenticated'));

    act(() => otherTabWrites(null));

    expect(screen.getByTestId('status').textContent).toBe('anonymous');
  });

  it('signs this tab in when another tab signs in', async () => {
    localStorage.clear();
    renderAuth();
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('anonymous'));

    act(() => otherTabWrites(JSON.stringify({ type: 'Bearer', value: 'tok-2' })));

    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('authenticated'));
  });

  it('re-reads the profile when the window regains focus', async () => {
    vi.spyOn(Date, 'now').mockReturnValue(0);
    renderAuth();
    await waitFor(() => expect(screen.getByTestId('status').textContent).toBe('authenticated'));
    expect(screen.getByTestId('email').textContent).toBe('unverified');

    confirmed = true;
    vi.spyOn(Date, 'now').mockReturnValue(60_000);
    act(() => {
      window.dispatchEvent(new Event('focus'));
    });

    await waitFor(() => expect(screen.getByTestId('email').textContent).toBe('verified'));
  });
});
