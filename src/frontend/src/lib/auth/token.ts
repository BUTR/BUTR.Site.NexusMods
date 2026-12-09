import { STORAGE_KEYS, readJson, writeJson, remove } from '@/lib/storage';
import { config } from '@/lib/config';
import { ApplicationRole } from '@/api/generated/model/applicationRole';

interface Token {
  type: string;
  value: string;
}

export function getToken(): Token | null {
  return readJson<Token>(STORAGE_KEYS.token);
}

export function setToken(token: Token): void {
  writeJson(STORAGE_KEYS.token, token);
}

export function clearToken(): void {
  remove(STORAGE_KEYS.token);
}

/** The demo role is stored in `value` (the JWT slot) so it survives a reload. */
export function demoToken(role: string): Token {
  return { type: 'demo', value: role };
}

export function isDemo(token: Token | null): boolean {
  return config.demoEnabled && token?.type === 'demo';
}

/** The role a stored demo token names; unknown values fall back to user. */
export function demoRole(token: Token | null): ApplicationRole {
  if (!isDemo(token)) return ApplicationRole.user;
  const known = Object.values(ApplicationRole) as string[];
  return known.includes(token!.value) ? (token!.value as ApplicationRole) : ApplicationRole.user;
}
