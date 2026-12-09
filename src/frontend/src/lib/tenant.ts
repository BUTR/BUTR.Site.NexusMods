import { STORAGE_KEYS, readString, writeString } from '@/lib/storage';
import { publicUrl } from '@/lib/publicUrl';

// The `Tenant` header value is the numeric id. This map only supplies labels and icons; the tenants
// a user may switch to come from the profile's availableTenants.
interface TenantMeta {
  id: number;
  name: string;
  gameDomain: string;
  /** NexusMods numeric game id (TenantUtils.*NexusModsId), used by staticstats.nexusmods.com. */
  nexusModsGameId: number;
  /** Monogram and colour for the sidebar icon fallback (see TenantIcon). */
  abbr: string;
  color: string;
}

export const TENANTS: Record<number, TenantMeta> = {
  1: {
    id: 1,
    name: 'Mount & Blade II: Bannerlord',
    gameDomain: 'mountandblade2bannerlord',
    nexusModsGameId: 3174,
    abbr: 'MB',
    color: '#9b2c2c',
  },
  2: {
    id: 2,
    name: 'RimWorld',
    gameDomain: 'rimworld',
    nexusModsGameId: 424,
    abbr: 'RW',
    color: '#c07a3e',
  },
  3: {
    id: 3,
    name: 'Stardew Valley',
    gameDomain: 'stardewvalley',
    nexusModsGameId: 1303,
    abbr: 'SV',
    color: '#4a9e3f',
  },
  4: {
    id: 4,
    name: 'Valheim',
    gameDomain: 'valheim',
    nexusModsGameId: 3667,
    abbr: 'VH',
    color: '#2f6f93',
  },
  5: {
    id: 5,
    name: 'Terraria',
    gameDomain: 'terraria',
    nexusModsGameId: 549,
    abbr: 'TR',
    color: '#5aa0c8',
  },
};

// 192px WebP icons; a tenant without an entry falls back to the monogram.
export const TENANT_ICONS: Record<number, string> = {
  1: publicUrl('games/bannerlord.webp'),
  2: publicUrl('games/rimworld.webp'),
  3: publicUrl('games/stardewvalley.webp'),
  4: publicUrl('games/valheim.webp'),
  5: publicUrl('games/terraria.webp'),
};

const DEFAULT_TENANT_ID = 1; // Bannerlord

function storedTenantId(): number {
  const stored = readString(STORAGE_KEYS.tenant);
  const parsed = stored ? Number(stored) : NaN;
  return Number.isFinite(parsed) && parsed in TENANTS ? parsed : DEFAULT_TENANT_ID;
}

// Per tab: storage only seeds a new tab, so a switch in another tab cannot change the `Tenant` header
// under this tab's UI.
let activeTenantId = storedTenantId();

export function getTenantId(): number {
  return activeTenantId;
}

export function setTenantId(id: number): void {
  activeTenantId = id;
  writeString(STORAGE_KEYS.tenant, String(id));
}

export function getTenantHeader(): string {
  return String(activeTenantId);
}

export function tenantName(id: number): string {
  return TENANTS[id]?.name ?? `Tenant ${id}`;
}
