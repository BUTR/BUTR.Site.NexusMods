// Maps semantic keys to the CSS-variable tints in styles/badges.css so badges follow the theme.

interface BadgeToken {
  key: string;
  label: string;
  hasBorder?: boolean;
}

// Display names of the backend statuses; must stay in sync with CrashReportStatus.cs.
export const STATUS_TOKENS: Record<string, BadgeToken> = {
  New: { key: 'new', label: 'New' },
  'Being Looked At': { key: 'looking', label: 'Being Looked At' },
  'Not My Fault': { key: 'notfault', label: 'Not My Fault' },
  'Known Issue': { key: 'known', label: 'Known Issue' },
  Duplicate: { key: 'duplicate', label: 'Duplicate' },
  'Cannot Reproduce': { key: 'cannotrepro', label: 'Cannot Reproduce' },
  Fixed: { key: 'fixed', label: 'Fixed' },
};

export const STATUS_ORDER = Object.keys(STATUS_TOKENS);

// Group-level statuses (CrashReportFingerprintStatus); share tints with the per-report statuses.
export const FP_STATUS_TOKENS: Record<string, BadgeToken> = {
  Unresolved: { key: 'new', label: 'Unresolved' },
  'Not My Fault': STATUS_TOKENS['Not My Fault'],
  'Known Issue': STATUS_TOKENS['Known Issue'],
  Duplicate: STATUS_TOKENS.Duplicate,
  'Cannot Reproduce': STATUS_TOKENS['Cannot Reproduce'],
  Fixed: STATUS_TOKENS.Fixed,
};

export const FP_STATUS_ORDER = Object.keys(FP_STATUS_TOKENS);

// ModProviderType names and identity providers.
export const PROVIDER_TOKENS: Record<string, BadgeToken> = {
  Site: { key: 'site', label: 'Site account' },
  NexusModsMod: { key: 'nexusmods', label: 'Nexus Mods' },
  NexusMods: { key: 'nexusmods', label: 'Nexus Mods' },
  SteamWorkshopItem: { key: 'steam', label: 'Steam Workshop' },
  Steam: { key: 'steam', label: 'Steam' },
  GitHubRepository: { key: 'github', label: 'GitHub' },
  GitHub: { key: 'github', label: 'GitHub' },
  Discord: { key: 'discord', label: 'Discord' },
  GOG: { key: 'gog', label: 'GOG' },
};

/** Display name for a provider or integration id; never shows the raw id ("NexusMods"). */
export function providerLabel(provider: string): string {
  return PROVIDER_TOKENS[provider]?.label ?? provider;
}

// ModListingLinkType names.
export const LINKTYPE_TOKENS: Record<string, BadgeToken> = {
  ByAPIConfirmation: { key: 'byapi', label: 'API-confirmed' },
  ByStaff: { key: 'bystaff', label: 'staff-linked' },
  BySystem: { key: 'bysystem', label: 'system' },
};

// ModuleLinkProvenance names.
export const PROVENANCE_TOKENS: Record<string, BadgeToken> = {
  Auto: { key: 'auto', label: 'file exposure' },
  Manual: { key: 'manual', label: 'staff link' },
  Pending: { key: 'pending', label: 'pending scan' },
};

export type FilterFamily = 'fmodule' | 'fgame' | 'fmv' | 'fdate' | 'ffp' | 'fmod' | 'fexc';

export function badgeStyle(key: string): { background: string; color: string } {
  return { background: `var(--b-${key}-bg)`, color: `var(--b-${key}-fg)` };
}

export function filterStyle(family: FilterFamily): {
  background: string;
  color: string;
  borderColor: string;
} {
  return {
    background: `var(--b-${family}-bg)`,
    color: `var(--b-${family}-fg)`,
    borderColor: `var(--b-${family}-bd)`,
  };
}
