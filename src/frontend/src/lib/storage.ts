// Key names match the previous Blazor client so stored values carry over.
export const STORAGE_KEYS = {
  token: 'token',
  tenant: 'tenant',
  settings: 'settings',
  theme: 'theme',
  crHideReminder: 'cr_hide_reminder',
  nexusmodsState: 'nexusmods_state',
  githubState: 'github_state',
  discordState: 'discord_state',
} as const;

export const SESSION_KEYS = {
  ssoToken: 'sso_token',
} as const;

export function readJson<T>(key: string): T | null {
  try {
    const raw = localStorage.getItem(key);
    return raw ? (JSON.parse(raw) as T) : null;
  } catch {
    return null;
  }
}

export function writeJson(key: string, value: unknown): void {
  localStorage.setItem(key, JSON.stringify(value));
}

export function readString(key: string): string | null {
  return localStorage.getItem(key);
}

export function writeString(key: string, value: string): void {
  localStorage.setItem(key, value);
}

export function remove(key: string): void {
  localStorage.removeItem(key);
}
