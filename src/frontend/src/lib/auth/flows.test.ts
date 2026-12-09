import { describe, it, expect, vi, beforeEach } from 'vitest';
import { ApiError } from '@/api/http';
import { loginWithSteamOpenId, NeedsRegistrationError, registerWithSteamOpenId } from './flows';

const steam = vi.hoisted(() => ({
  authenticate: vi.fn(),
  register: vi.fn(),
}));

vi.mock('@/api/generated/steam/steam', () => ({
  steamAuthenticateViaOpenId: steam.authenticate,
  steamRegisterViaOpenId: steam.register,
  steamOpenIdUrl: vi.fn(),
}));

beforeEach(() => vi.clearAllMocks());

describe('Steam sign-in for an identity with no account', () => {
  it('carries the registration ticket from the 404 body', async () => {
    steam.authenticate.mockRejectedValue(
      new ApiError(404, { value: null, error: { status: 404, registrationTicket: 'ticket-1' } }),
    );

    const error = await loginWithSteamOpenId({}).catch((e: unknown) => e);
    expect(error).toBeInstanceOf(NeedsRegistrationError);
    expect((error as NeedsRegistrationError).registrationTicket).toBe('ticket-1');
  });

  it('sends the ticket with the registration', async () => {
    steam.register.mockResolvedValue({
      status: 200,
      data: { value: { token: 't', profile: { name: 'n' } } },
    });

    await registerWithSteamOpenId({ a: 'b' }, null, 'ticket-1');
    expect(steam.register).toHaveBeenCalledWith({
      queries: { a: 'b' },
      email: undefined,
      registrationTicket: 'ticket-1',
    });
  });
});
