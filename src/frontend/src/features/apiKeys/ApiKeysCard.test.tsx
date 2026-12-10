import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { ApiKeysCard } from './ApiKeysCard';

const mocks = vi.hoisted(() => ({
  keys: [] as { id: string; name: string; keyPrefix: string; createdAt: string }[],
  apiKeysList: vi.fn(),
  apiKeysCreate: vi.fn(),
  apiKeysRevoke: vi.fn(),
}));

vi.mock('@/lib/auth/AuthContext', () => ({ useAuth: () => ({ status: 'authenticated' }) }));
vi.mock('@tanstack/react-router', () => ({
  Link: ({ to, children }: { to: string; children: ReactNode }) => <a href={to}>{children}</a>,
}));
vi.mock('@/api/generated/api-keys/api-keys', () => ({
  apiKeysList: mocks.apiKeysList,
  apiKeysCreate: mocks.apiKeysCreate,
  apiKeysRevoke: mocks.apiKeysRevoke,
}));

function renderCard() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ApiKeysCard />
    </QueryClientProvider>,
  );
}

beforeEach(() => {
  vi.clearAllMocks();
  mocks.keys = [
    { id: 'k1', name: 'triage-bot', keyPrefix: 'butr_ab', createdAt: '2026-01-01T00:00:00Z' },
  ];
  mocks.apiKeysList.mockImplementation(async () => ({ data: { value: mocks.keys } }));
});

describe('ApiKeysCard', () => {
  it('revokes only after confirmation', async () => {
    mocks.apiKeysRevoke.mockResolvedValue({ data: { value: null } });
    renderCard();
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Revoke triage-bot' }));
    expect(mocks.apiKeysRevoke).not.toHaveBeenCalled();
    expect(screen.getByRole('alertdialog')).toHaveTextContent('Revoke triage-bot?');

    await user.click(screen.getByRole('button', { name: 'Cancel' }));
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(mocks.apiKeysRevoke).not.toHaveBeenCalled();

    await user.click(screen.getByRole('button', { name: 'Revoke triage-bot' }));
    await user.click(screen.getByRole('button', { name: 'Revoke key' }));
    expect(mocks.apiKeysRevoke).toHaveBeenCalledExactlyOnceWith('k1');
  });

  it('clears the one-time key banner when that key is revoked', async () => {
    mocks.apiKeysCreate.mockImplementation(async () => {
      mocks.keys = [
        ...mocks.keys,
        { id: 'k2', name: 'ci', keyPrefix: 'butr_cd', createdAt: '2026-01-02T00:00:00Z' },
      ];
      return { data: { value: { id: 'k2', name: 'ci', key: 'butr_secret', createdAt: '' } } };
    });
    mocks.apiKeysRevoke.mockResolvedValue({ data: { value: null } });
    renderCard();
    const user = userEvent.setup();

    await user.type(await screen.findByLabelText('New key name'), 'ci{Enter}');
    expect(await screen.findByText('butr_secret')).toBeInTheDocument();

    await user.click(await screen.findByRole('button', { name: 'Revoke triage-bot' }));
    await user.click(screen.getByRole('button', { name: 'Revoke key' }));
    await waitFor(() => expect(mocks.apiKeysRevoke).toHaveBeenCalledWith('k1'));
    expect(screen.getByText('butr_secret')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Revoke ci' }));
    await user.click(screen.getByRole('button', { name: 'Revoke key' }));
    await waitFor(() => expect(screen.queryByText('butr_secret')).not.toBeInTheDocument());
  });

  it('creates one key when Enter is pressed again while the first request is pending', async () => {
    let resolve: (v: unknown) => void = () => {};
    mocks.apiKeysCreate.mockReturnValue(new Promise((r) => (resolve = r)));
    renderCard();
    const user = userEvent.setup();

    const input = await screen.findByLabelText('New key name');
    await user.type(input, 'ci{Enter}{Enter}');
    expect(mocks.apiKeysCreate).toHaveBeenCalledOnce();
    resolve({ data: { value: { id: 'k2', name: 'ci', key: 'x', createdAt: '' } } });
  });
});
