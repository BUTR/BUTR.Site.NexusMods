import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { IntegrationCallbackScreen } from './IntegrationCallbackScreen';
import { ApiError } from '@/api/http';
import { stashSteamReturnUrl } from '@/lib/auth/returnUrl';
import type { AccountMergeConflictModel } from '@/api/generated/model/accountMergeConflictModel';

const mocks = vi.hoisted(() => ({
  auth: { status: 'anonymous' as string, isDemo: false, applyProfile: vi.fn() },
  loginWithSteamOpenId: vi.fn(),
  registerWithSteamOpenId: vi.fn(),
  completeProviderLink: vi.fn(),
  confirmAccountMerge: vi.fn(),
  startProviderLink: vi.fn(),
  navigate: vi.fn(),
}));

vi.mock('@/lib/auth/AuthContext', () => ({ useAuth: () => mocks.auth }));
vi.mock('@/lib/auth/flows', () => ({
  loginWithSteamOpenId: mocks.loginWithSteamOpenId,
  registerWithSteamOpenId: mocks.registerWithSteamOpenId,
  NeedsRegistrationError: class NeedsRegistrationError extends Error {
    registrationTicket: string | null;
    constructor(registrationTicket: string | null = null) {
      super('not registered');
      this.registrationTicket = registrationTicket;
    }
  },
}));
vi.mock('./api', () => ({
  completeProviderLink: mocks.completeProviderLink,
  confirmAccountMerge: mocks.confirmAccountMerge,
  startProviderLink: mocks.startProviderLink,
  useInvalidateIntegrations: () => vi.fn(),
}));
vi.mock('@tanstack/react-router', () => ({
  useNavigate: () => mocks.navigate,
  useRouter: () => ({ options: { parseSearch: (s: string) => ({ raw: s }) } }),
  Link: ({ to, children }: { to: string; children: ReactNode }) => <a href={to}>{children}</a>,
}));

// The default mocks never resolve; these tests assert the in-flight UI state.
beforeEach(() => {
  vi.clearAllMocks();
  sessionStorage.clear();
  mocks.auth.status = 'anonymous';
  mocks.loginWithSteamOpenId.mockReturnValue(new Promise(() => {}));
  mocks.completeProviderLink.mockReturnValue(new Promise(() => {}));
});

describe('IntegrationCallbackScreen', () => {
  it('calls a Steam return on an anonymous session a sign-in, not a link', () => {
    render(<IntegrationCallbackScreen provider="Steam" />);

    expect(screen.getByRole('heading')).toHaveTextContent('Sign in with Steam');
    expect(screen.getByText('Signing you in…')).toBeInTheDocument();
    expect(screen.queryByText(/Link Steam account/)).not.toBeInTheDocument();
  });

  it('still calls it linking when the session is already signed in', () => {
    mocks.auth.status = 'authenticated';
    render(<IntegrationCallbackScreen provider="Steam" />);

    expect(screen.getByRole('heading')).toHaveTextContent('Link Steam account');
  });

  // Loading a Steam callback URL someone else sent must not link their Steam identity here.
  it('links a Steam account only after the user confirms', async () => {
    mocks.auth.status = 'authenticated';
    render(<IntegrationCallbackScreen provider="Steam" />);
    const user = userEvent.setup();

    const confirm = await screen.findByRole('button', { name: 'Link Steam account' });
    expect(mocks.completeProviderLink).not.toHaveBeenCalled();

    await user.click(confirm);
    expect(mocks.completeProviderLink).toHaveBeenCalledWith('Steam', expect.any(Object));
  });

  // The heading must not relabel to "Link Steam account" once sign-in flips status to authed.
  it('does not relabel itself when the sign-in it is running succeeds', () => {
    const { rerender } = render(<IntegrationCallbackScreen provider="Steam" />);
    mocks.auth.status = 'authenticated';
    rerender(<IntegrationCallbackScreen provider="Steam" />);

    expect(screen.getByRole('heading')).toHaveTextContent('Sign in with Steam');
  });

  it('sends a failed sign-in back to the login page, which is the only page it can reach', async () => {
    mocks.loginWithSteamOpenId.mockRejectedValue(new Error('Steam said no'));
    render(<IntegrationCallbackScreen provider="Steam" />);

    expect(await screen.findByText('Steam said no')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Back to sign-in' })).toHaveAttribute('href', '/login');
  });

  // Steam burns the assertion on sign-in, so registration must redeem the ticket the 404 carried.
  it('registers a first-time Steam user with the ticket from the failed sign-in', async () => {
    const { NeedsRegistrationError } = await import('@/lib/auth/flows');
    mocks.loginWithSteamOpenId.mockRejectedValue(new NeedsRegistrationError('ticket-1'));
    mocks.registerWithSteamOpenId.mockReturnValue(new Promise(() => {}));
    render(<IntegrationCallbackScreen provider="Steam" />);
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Create account' }));
    expect(mocks.registerWithSteamOpenId).toHaveBeenCalledWith(
      expect.any(Object),
      null,
      'ticket-1',
    );
  });

  it('returns a Steam sign-in to the page the login was started from', async () => {
    stashSteamReturnUrl('/crash-reports?fp=abc');
    mocks.loginWithSteamOpenId.mockResolvedValue({});
    render(<IntegrationCallbackScreen provider="Steam" />);

    await waitFor(() =>
      expect(mocks.navigate).toHaveBeenCalledWith(
        expect.objectContaining({ to: '/crash-reports', search: { raw: '?fp=abc' } }),
      ),
    );
    expect(sessionStorage.length).toBe(0);
  });

  it('falls back to Crash Reports when no return URL was stashed', async () => {
    mocks.loginWithSteamOpenId.mockResolvedValue({});
    render(<IntegrationCallbackScreen provider="Steam" />);

    await waitFor(() =>
      expect(mocks.navigate).toHaveBeenCalledWith({ to: '/crash-reports', replace: true }),
    );
  });

  it('ignores a stashed return URL that points off-site', async () => {
    sessionStorage.setItem('steam_return_url', '//evil.example/x');
    mocks.loginWithSteamOpenId.mockResolvedValue({});
    render(<IntegrationCallbackScreen provider="Steam" />);

    await waitFor(() =>
      expect(mocks.navigate).toHaveBeenCalledWith({ to: '/crash-reports', replace: true }),
    );
  });

  it('sends a finished link back to the profile it was started from', async () => {
    mocks.auth.status = 'authenticated';
    mocks.completeProviderLink.mockResolvedValue({ linked: true, conflict: null });
    render(<IntegrationCallbackScreen provider="GitHub" />);

    expect(await screen.findByText('GitHub account linked.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Back to Profile' })).toHaveAttribute(
      'href',
      '/profile',
    );
  });
});

describe('IntegrationCallbackScreen merge confirmation', () => {
  const conflict = (over: Partial<AccountMergeConflictModel> = {}): AccountMergeConflictModel => ({
    integrations: ['Steam'] as AccountMergeConflictModel['integrations'],
    linkedListingCount: 2,
    staffModGrantCount: 0,
    moduleGrantCount: 0,
    roles: [],
    canMerge: true,
    mergeTicket: 'ticket-abc',
    ...over,
  });

  const openConflict = async (over?: Partial<AccountMergeConflictModel>) => {
    mocks.auth.status = 'authenticated';
    mocks.completeProviderLink.mockResolvedValue({ linked: false, conflict: conflict(over) });
    render(<IntegrationCallbackScreen provider="Steam" />);
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: 'Link Steam account' }));
    return user;
  };

  it('redeems the ticket instead of visiting the provider again', async () => {
    const user = await openConflict();
    mocks.confirmAccountMerge.mockResolvedValue(undefined);

    await user.click(await screen.findByRole('button', { name: 'Merge accounts' }));

    expect(mocks.confirmAccountMerge).toHaveBeenCalledWith('ticket-abc');
    expect(mocks.startProviderLink).not.toHaveBeenCalled();
    expect(await screen.findByText(/Accounts merged/)).toBeInTheDocument();
  });

  it('no longer promises a second authorization', async () => {
    await openConflict();

    expect(await screen.findByText(/cannot be undone/)).toBeInTheDocument();
    expect(screen.queryByText(/re-runs the Steam authorization/)).not.toBeInTheDocument();
  });

  it('lists the API keys and webhooks that move with the account', async () => {
    await openConflict({ apiKeyCount: 2, webhookSubscriptionCount: 1 });

    expect(await screen.findByText('2 API keys')).toBeInTheDocument();
    expect(screen.getByText('1 webhook subscription')).toBeInTheDocument();
  });

  it('offers no merge button at all when the conflict came without a ticket', async () => {
    await openConflict({ mergeTicket: null });

    expect(await screen.findByText(/no longer valid/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Merge accounts' })).not.toBeInTheDocument();
  });

  // A real ApiError is required; a plain Error would hit apiErrorMessage's fallback.
  it('surfaces the server reason for a rejected ticket, not "API error 400"', async () => {
    const user = await openConflict();
    mocks.confirmAccountMerge.mockRejectedValue(
      new ApiError(400, { error: { detail: 'This merge confirmation has expired.' } }),
    );

    await user.click(await screen.findByRole('button', { name: 'Merge accounts' }));

    expect(await screen.findByText('This merge confirmation has expired.')).toBeInTheDocument();
    expect(screen.queryByText(/API error 400/)).not.toBeInTheDocument();
  });

  it('surfaces the server reason when the link itself is refused', async () => {
    mocks.auth.status = 'authenticated';
    mocks.completeProviderLink.mockRejectedValue(
      new ApiError(400, { error: { detail: 'That Steam account is already linked elsewhere.' } }),
    );

    render(<IntegrationCallbackScreen provider="Steam" />);
    await userEvent
      .setup()
      .click(await screen.findByRole('button', { name: 'Link Steam account' }));

    expect(
      await screen.findByText('That Steam account is already linked elsewhere.'),
    ).toBeInTheDocument();
    expect(screen.queryByText(/API error 400/)).not.toBeInTheDocument();
  });

  it('explains rather than offers when the two accounts cannot be merged', async () => {
    await openConflict({ canMerge: false, mergeTicket: null });

    expect(await screen.findByText(/cannot be merged automatically/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Merge accounts' })).not.toBeInTheDocument();
  });
});
