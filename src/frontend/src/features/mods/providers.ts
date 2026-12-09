import { getTenantId, TENANTS } from '@/lib/tenant';

export type ParseResult = { id: string } | { error: string };

export interface ModProviderDef {
  provider: string;
  label: string;
  placeholder: string;
  /** `tenantId` scopes Nexus Mods URLs to the active game. */
  parse: (input: string, tenantId: number) => ParseResult;
  requires?: 'nexusMods' | 'steam' | 'github';
  // A mod may hold several listings from this provider; Steam Workshop mods are often split.
  allowsMultiple?: boolean;
}

function toUrl(input: string): URL | null {
  const value = input.trim();
  if (!/^[a-z][a-z0-9+.-]*:\/\//i.test(value) && !/^[^/\s]+\.[a-z]{2,}\//i.test(value)) return null;
  try {
    return new URL(/^[a-z][a-z0-9+.-]*:\/\//i.test(value) ? value : `https://${value}`);
  } catch {
    return null;
  }
}

const isHost = (url: URL, domain: string) =>
  url.hostname === domain || url.hostname.endsWith(`.${domain}`);

const BARE_ID = /^\d+$/;

/** Bare id, or `nexusmods.com/<gameDomain>/mods/<id>` for the active tenant's game only. */
export function parseNexusModsInput(input: string, tenantId: number): ParseResult {
  const value = input.trim();
  if (BARE_ID.test(value)) return { id: value };
  const url = toUrl(value);
  if (!url || !isHost(url, 'nexusmods.com'))
    return { error: 'Enter a Nexus Mods mod URL or a numeric mod id.' };
  const match = url.pathname.match(/^\/([^/]+)\/mods\/(\d+)(?:\/|$)/);
  if (!match) return { error: 'That Nexus Mods URL does not point to a mod page.' };
  const [, domain, id] = match;
  const expected = TENANTS[tenantId];
  if (!expected) return { error: 'The current game has no Nexus Mods domain.' };
  if (domain.toLowerCase() !== expected.gameDomain)
    return {
      error: `That mod is for another game (${domain}). Link a ${expected.name} mod (nexusmods.com/${expected.gameDomain}/mods/…), or switch game first.`,
    };
  return { id };
}

/** Bare id, or a steamcommunity.com workshop/sharedfiles URL carrying `?id=`. */
export function parseSteamWorkshopInput(input: string): ParseResult {
  const value = input.trim();
  if (BARE_ID.test(value)) return { id: value };
  const url = toUrl(value);
  if (
    !url ||
    !isHost(url, 'steamcommunity.com') ||
    !/^\/(sharedfiles|workshop)\//.test(url.pathname)
  )
    return { error: 'Enter a Steam Workshop item URL (steamcommunity.com) or a numeric item id.' };
  const id = url.searchParams.get('id');
  if (!id || !BARE_ID.test(id)) return { error: 'That Steam Workshop URL has no item id.' };
  return { id };
}

export function parseGitHubInput(input: string): ParseResult {
  const value = input.trim();
  const m = value.match(/github\.com\/([^/]+\/[^/?#]+)/);
  if (m) return { id: m[1].replace(/\.git$/, '') };
  return /^[^/\s]+\/[^/\s]+$/.test(value)
    ? { id: value }
    : { error: 'Enter a GitHub repository URL or owner/repo.' };
}

export const MOD_PROVIDERS: ModProviderDef[] = [
  {
    provider: 'NexusModsMod',
    label: 'Nexus Mods',
    placeholder: 'https://nexusmods.com/mountandblade2bannerlord/mods/123',
    parse: parseNexusModsInput,
    requires: 'nexusMods',
  },
  {
    provider: 'SteamWorkshopItem',
    label: 'Steam Workshop',
    placeholder: 'https://steamcommunity.com/sharedfiles/filedetails/?id=123',
    parse: parseSteamWorkshopInput,
    requires: 'steam',
    allowsMultiple: true,
  },
  {
    provider: 'GitHubRepository',
    label: 'GitHub',
    placeholder: 'https://github.com/owner/repo',
    parse: parseGitHubInput,
    requires: 'github',
  },
];

/** Placeholder naming the active game, so the expected URL shape is visible before typing. */
export function providerPlaceholder(def: ModProviderDef, tenantId: number): string {
  if (def.provider !== 'NexusModsMod') return def.placeholder;
  const domain = TENANTS[tenantId]?.gameDomain;
  return domain ? `https://nexusmods.com/${domain}/mods/123` : def.placeholder;
}

// Nexus Mods URLs need the tenant's game domain. GitHub listings are keyed by numeric repo id, so
// the URL uses the "owner/repo" name; the id is the fallback when the name is not "owner/repo".
export function sourceUrl(provider: string, id: string, name?: string | null): string | null {
  switch (provider) {
    case 'NexusModsMod': {
      const gameDomain = TENANTS[getTenantId()]?.gameDomain;
      return gameDomain ? `https://www.nexusmods.com/${gameDomain}/mods/${id}` : null;
    }
    case 'SteamWorkshopItem':
      return `https://steamcommunity.com/sharedfiles/filedetails/?id=${id}`;
    case 'GitHubRepository': {
      const ownerRepo = name && name.includes('/') ? name : id;
      return /^[^/]+\/[^/]+$/.test(ownerRepo) ? `https://github.com/${ownerRepo}` : null;
    }
    default:
      return null;
  }
}

export function providerAvailable(
  def: ModProviderDef,
  linked: { nexusMods: boolean; steam: boolean; github: boolean },
): boolean {
  if (!def.requires) return true;
  return linked[def.requires];
}
