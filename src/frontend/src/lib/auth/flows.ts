import {
  nexusModsAuthenticateViaApiKey,
  nexusModsRegisterViaApiKey,
} from '@/api/generated/nexus-mods/nexus-mods';
import {
  steamAuthenticateViaOpenId,
  steamRegisterViaOpenId,
  steamOpenIdUrl,
} from '@/api/generated/steam/steam';
import type { ProfileModel, SteamOpenIdUrlModel, TokenResponse } from '@/api/generated/model';
import { setToken } from './token';
import { ApiError, unwrap } from '@/api/http';
import { SESSION_KEYS } from '@/lib/storage';

// Authenticate returns 404 when the identity has no account yet; the caller must register instead.
// Steam's 404 carries a ticket: the sign-in spent the assertion, so registration redeems that.
export class NeedsRegistrationError extends Error {
  readonly registrationTicket: string | null;

  constructor(registrationTicket: string | null = null) {
    super('This account is not registered yet.');
    this.name = 'NeedsRegistrationError';
    this.registrationTicket = registrationTicket;
  }
}

function registrationTicketOf(e: ApiError): string | null {
  const ticket = (e.body as { error?: { registrationTicket?: unknown } } | undefined)?.error
    ?.registrationTicket;
  return typeof ticket === 'string' ? ticket : null;
}

function isNotFound(e: unknown): boolean {
  return e instanceof ApiError && e.status === 404;
}

function persist(tokenResponse: TokenResponse | null, type: string): ProfileModel {
  if (!tokenResponse) throw new Error('Authentication failed');
  setToken({ type, value: tokenResponse.token });
  return tokenResponse.profile;
}

export async function loginWithApiKey(apiKey: string): Promise<ProfileModel> {
  try {
    const res = await nexusModsAuthenticateViaApiKey({ apiKey });
    return persist(unwrap<TokenResponse | null>(res), 'NexusMods');
  } catch (e) {
    if (isNotFound(e)) throw new NeedsRegistrationError();
    throw e;
  }
}

export async function registerWithApiKey(
  apiKey: string,
  email: string | null,
): Promise<ProfileModel> {
  const res = await nexusModsRegisterViaApiKey({ apiKey, email: email || undefined });
  return persist(unwrap<TokenResponse | null>(res), 'NexusMods');
}

export async function loginWithSteamOpenId(queries: Record<string, string>): Promise<ProfileModel> {
  try {
    const res = await steamAuthenticateViaOpenId({ queries });
    return persist(unwrap<TokenResponse | null>(res), 'Steam');
  } catch (e) {
    if (isNotFound(e)) throw new NeedsRegistrationError(registrationTicketOf(e as ApiError));
    throw e;
  }
}

export async function registerWithSteamOpenId(
  queries: Record<string, string>,
  email: string | null,
  registrationTicket: string | null,
): Promise<ProfileModel> {
  const res = await steamRegisterViaOpenId({
    queries,
    email: email || undefined,
    registrationTicket: registrationTicket ?? undefined,
  });
  return persist(unwrap<TokenResponse | null>(res), 'Steam');
}

export async function getSteamOpenIdRedirectUrl(): Promise<string> {
  const res = await steamOpenIdUrl();
  const value = unwrap<SteamOpenIdUrlModel | null>(res);
  if (!value?.url) throw new Error('Could not obtain Steam OpenID URL');
  return value.url;
}

// NexusMods SSO over WebSocket (protocol 2): connect, receive a connection_token (persisted so a
// reconnect resumes), open the Nexus authorize page, then receive the api_key.

interface SSOResponse {
  success: boolean;
  data?: { connection_token?: string; api_key?: string };
}

export interface SsoHandle {
  cancel: () => void;
}

interface SsoCallbacks {
  onAuthorizeUrl: (url: string) => void;
  onApiKey: (apiKey: string) => void;
  onError: (message: string) => void;
}

const SSO_URL = 'wss://sso.nexusmods.com';
const APP_SLUG = 'butr';

export function startNexusModsSso(cb: SsoCallbacks): SsoHandle {
  const uuid = crypto.randomUUID();
  const ws = new WebSocket(SSO_URL);
  let closed = false;

  ws.onopen = () => {
    const token = sessionStorage.getItem(SESSION_KEYS.ssoToken);
    ws.send(JSON.stringify({ id: uuid, token: token ?? null, protocol: 2 }));
  };

  ws.onmessage = (event) => {
    let response: SSOResponse;
    try {
      response = JSON.parse(String(event.data));
    } catch {
      return;
    }
    if (!response.success || !response.data) return;

    if (response.data.connection_token) {
      sessionStorage.setItem(SESSION_KEYS.ssoToken, response.data.connection_token);
      cb.onAuthorizeUrl(`https://www.nexusmods.com/sso?id=${uuid}&application=${APP_SLUG}`);
    }
    if (response.data.api_key) {
      cb.onApiKey(response.data.api_key);
    }
  };

  ws.onerror = () => {
    if (!closed) cb.onError('SSO connection failed');
  };

  return {
    cancel: () => {
      closed = true;
      try {
        ws.close();
      } catch {
        /* ignored */
      }
    },
  };
}
