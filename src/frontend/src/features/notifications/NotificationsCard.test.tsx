import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { NotificationsCard } from './NotificationsCard';

const mocks = vi.hoisted(() => ({
  get: vi.fn(),
  update: vi.fn(),
}));

vi.mock('@/lib/auth/AuthContext', () => ({ useAuth: () => ({ status: 'authenticated' }) }));
vi.mock('@/api/generated/notifications/notifications', () => ({
  notificationsGetPreferences: mocks.get,
  notificationsUpdatePreferences: mocks.update,
}));

function renderCard() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <NotificationsCard />
    </QueryClientProvider>,
  );
}

beforeEach(() => {
  vi.clearAllMocks();
  mocks.get.mockResolvedValue({
    data: {
      value: {
        preferences: [{ type: 'NewCrashReportFingerprint', email: false, discord: false }],
        discordMode: 'DirectMessage',
        discordWebhookUrl: null,
        emailAvailable: true,
        discordLinked: false,
      },
    },
  });
  mocks.update.mockResolvedValue({ data: { value: null } });
});

describe('NotificationsCard', () => {
  it('names each checkbox by row and channel', async () => {
    renderCard();
    expect(
      await screen.findByRole('checkbox', { name: 'New unique crash — Email' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: 'New unique crash — Discord' })).toBeDisabled();
  });

  // Webhook → tick Discord → back to direct messages without a linked Discord account.
  it('does not leave an unreachable Discord tick stuck on', async () => {
    renderCard();
    const user = userEvent.setup();
    const discord = await screen.findByRole('checkbox', { name: 'New unique crash — Discord' });

    await user.click(screen.getByRole('button', { name: 'Webhook' }));
    await user.type(
      screen.getByPlaceholderText('https://discord.com/api/webhooks/…'),
      'https://discord.com/api/webhooks/1/x',
    );
    await user.click(discord);
    expect(discord).toBeChecked();

    await user.click(screen.getByRole('button', { name: 'Direct message' }));
    expect(discord).not.toBeChecked();

    await user.click(screen.getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(mocks.update).toHaveBeenCalledOnce());
    expect(mocks.update.mock.calls[0][0].preferences[0].discord).toBe(false);
  });

  it('keeps a ticked box editable when its channel is unavailable', async () => {
    mocks.get.mockResolvedValue({
      data: {
        value: {
          preferences: [{ type: 'NewCrashReportFingerprint', email: false, discord: true }],
          discordMode: 'DirectMessage',
          discordWebhookUrl: null,
          emailAvailable: true,
          discordLinked: false,
        },
      },
    });
    renderCard();
    const user = userEvent.setup();
    const discord = await screen.findByRole('checkbox', { name: 'New unique crash — Discord' });

    expect(discord).toBeEnabled();
    await user.click(discord);
    expect(discord).not.toBeChecked();
    expect(discord).toBeDisabled();
  });
});
