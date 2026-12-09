import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { WebhooksCard } from './WebhooksCard';
import { ApiError } from '@/api/http';

const sub = (id: string, name: string) => ({
  subscriptionId: id,
  name,
  url: `https://example.com/${id}`,
  eventTypes: [],
  enabled: true,
  consecutiveFailures: 0,
});

const mocks = vi.hoisted(() => ({
  subs: [] as ReturnType<typeof sub>[],
  list: vi.fn(),
  create: vi.fn(),
  update: vi.fn(),
  remove: vi.fn(),
  deliveries: vi.fn(),
}));

vi.mock('@/lib/auth/AuthContext', () => ({ useAuth: () => ({ status: 'authenticated' }) }));
vi.mock('@tanstack/react-router', () => ({
  Link: ({ to, children }: { to: string; children: ReactNode }) => <a href={to}>{children}</a>,
}));
vi.mock('@/api/generated/webhook-subscriptions/webhook-subscriptions', () => ({
  webhookSubscriptionsList: mocks.list,
  webhookSubscriptionsCreate: mocks.create,
  webhookSubscriptionsUpdate: mocks.update,
  webhookSubscriptionsDelete: mocks.remove,
  webhookSubscriptionsDeliveries: mocks.deliveries,
}));

function renderCard() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <WebhooksCard />
    </QueryClientProvider>,
  );
}

beforeEach(() => {
  vi.clearAllMocks();
  mocks.subs = [sub('w1', 'triage')];
  mocks.list.mockImplementation(async () => ({ data: { value: mocks.subs } }));
});

describe('WebhooksCard', () => {
  it('deletes only after confirmation and drops the secret banner of the deleted webhook', async () => {
    mocks.create.mockImplementation(async () => {
      mocks.subs = [...mocks.subs, sub('w2', 'new')];
      return {
        data: {
          value: { subscriptionId: 'w2', name: 'new', url: '', eventTypes: [], secret: 's3cret' },
        },
      };
    });
    mocks.remove.mockImplementation(async (id: string) => {
      mocks.subs = mocks.subs.filter((s) => s.subscriptionId !== id);
      return { data: { value: null } };
    });
    renderCard();
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'New webhook' }));
    await user.type(screen.getByLabelText('Name'), 'new');
    await user.type(screen.getByLabelText('Endpoint URL (https)'), 'https://example.com/w2');
    await user.click(screen.getByRole('button', { name: 'Create' }));
    expect(await screen.findByText('s3cret')).toBeInTheDocument();

    await user.click(await screen.findByRole('button', { name: 'Delete new' }));
    expect(mocks.remove).not.toHaveBeenCalled();
    await user.click(screen.getByRole('button', { name: 'Delete webhook' }));

    await waitFor(() => expect(mocks.remove).toHaveBeenCalledExactlyOnceWith('w2'));
    await waitFor(() => expect(screen.queryByText('s3cret')).not.toBeInTheDocument());
  });

  it('reports a failed deliveries load with a retry instead of "No deliveries yet"', async () => {
    mocks.deliveries.mockRejectedValueOnce(new ApiError(503, undefined));
    mocks.deliveries.mockResolvedValueOnce({
      data: {
        value: [
          {
            deliveryId: 'd1',
            status: 'Failed',
            eventType: 'crash.new',
            createdAt: '2026-01-01T00:00:00Z',
            attempts: 1,
            lastError: 'connection refused by the remote host after a very long wait',
          },
        ],
      },
    });
    renderCard();
    const user = userEvent.setup();

    await user.click(await screen.findByRole('button', { name: 'Deliveries' }));
    expect(await screen.findByText('Could not load deliveries.')).toBeInTheDocument();
    expect(screen.queryByText('No deliveries yet.')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Retry' }));
    const error = await screen.findByRole('button', { name: /connection refused/ });
    expect(error).toHaveAttribute('title', expect.stringContaining('very long wait'));

    await user.click(error);
    expect(error).toHaveAttribute('aria-expanded', 'true');
  });
});
