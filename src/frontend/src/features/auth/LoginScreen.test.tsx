import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { LoginScreen } from './LoginScreen';
import { ApiError } from '@/api/http';

const mocks = vi.hoisted(() => ({
  loginWithApiKey: vi.fn(),
  registerWithApiKey: vi.fn(),
  getSteamOpenIdRedirectUrl: vi.fn(),
  search: { returnUrl: undefined as string | undefined },
}));

vi.mock('@/lib/auth/AuthContext', () => ({
  useAuth: () => ({ demoLogin: vi.fn(), applyProfile: vi.fn(), status: 'anonymous' }),
}));
vi.mock('@/lib/auth/flows', () => ({
  loginWithApiKey: mocks.loginWithApiKey,
  registerWithApiKey: mocks.registerWithApiKey,
  getSteamOpenIdRedirectUrl: mocks.getSteamOpenIdRedirectUrl,
  startNexusModsSso: () => ({ cancel: () => {} }),
  NeedsRegistrationError: class NeedsRegistrationError extends Error {},
}));
vi.mock('@tanstack/react-router', () => ({
  useNavigate: () => vi.fn(),
  useRouter: () => ({ options: { parseSearch: () => ({}) } }),
  useSearch: () => mocks.search,
  Link: ({ to, children }: { to: string; children: ReactNode }) => <a href={to}>{children}</a>,
}));

beforeEach(() => {
  vi.clearAllMocks();
  sessionStorage.clear();
  mocks.search.returnUrl = undefined;
});

async function openApiKeyForm() {
  const user = userEvent.setup();
  render(<LoginScreen />);
  await user.click(screen.getByRole('button', { name: 'Use a Nexus Mods API key instead' }));
  return user;
}

describe('LoginScreen API key sign-in', () => {
  it('submits on Enter', async () => {
    mocks.loginWithApiKey.mockReturnValue(new Promise(() => {}));
    const user = await openApiKeyForm();

    await user.type(screen.getByLabelText('Nexus Mods API key'), 'key-1{Enter}');

    expect(mocks.loginWithApiKey).toHaveBeenCalledExactlyOnceWith('key-1');
    expect(screen.getByRole('button', { name: 'Signing in…' })).toBeDisabled();
  });

  it('says a 429 is rate limiting, not a bad key', async () => {
    mocks.loginWithApiKey.mockRejectedValue(new ApiError(429, undefined, 30));
    const user = await openApiKeyForm();

    await user.type(screen.getByLabelText('Nexus Mods API key'), 'key-1{Enter}');

    expect(await screen.findByRole('alert')).toHaveTextContent(/Too many requests.*30 seconds/);
    expect(screen.queryByText('Invalid API key.')).not.toBeInTheDocument();
  });

  it('still calls a refused key invalid', async () => {
    mocks.loginWithApiKey.mockRejectedValue(new ApiError(401, undefined));
    const user = await openApiKeyForm();

    await user.type(screen.getByLabelText('Nexus Mods API key'), 'bad{Enter}');

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid API key.');
  });
});

describe('LoginScreen Steam sign-in', () => {
  it('keeps the return URL across the Steam redirect', async () => {
    mocks.search.returnUrl = '/mods?page=2';
    mocks.getSteamOpenIdRedirectUrl.mockResolvedValue('#steam');
    const user = userEvent.setup();
    render(<LoginScreen />);

    await user.click(screen.getByRole('button', { name: 'Log in via Steam' }));

    await waitFor(() => expect(sessionStorage.getItem('steam_return_url')).toBe('/mods?page=2'));
  });

  it('stashes the return URL for the Steam round trip', async () => {
    mocks.search.returnUrl = '/mods?page=2';
    mocks.getSteamOpenIdRedirectUrl.mockRejectedValue(new Error('stop before leaving the page'));
    const user = userEvent.setup();
    render(<LoginScreen />);

    await user.click(screen.getByRole('button', { name: 'Log in via Steam' }));

    await waitFor(() => expect(mocks.getSteamOpenIdRedirectUrl).toHaveBeenCalled());
    // A failed start must not leave a stash behind for a later, unrelated callback.
    expect(sessionStorage.getItem('steam_return_url')).toBeNull();
  });
});
