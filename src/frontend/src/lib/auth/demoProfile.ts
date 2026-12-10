import type { ProfileModel } from '@/api/generated/model';
import { ROLES, type RoleName } from './roles';

/** Inline data URI so demo mode makes no network requests. */
const DEMO_AVATAR =
  'data:image/svg+xml;utf8,' +
  encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64">' +
      '<rect width="64" height="64" rx="32" fill="#b0a069"/>' +
      '<text x="32" y="43" font-family="sans-serif" font-size="30" font-weight="600" ' +
      'text-anchor="middle" fill="#2a2723">P</text></svg>',
  );

export function makeDemoProfile(role: RoleName = ROLES.user): ProfileModel {
  const bannerlord = { tenantId: 1, name: 'Mount & Blade II: Bannerlord' };
  return {
    userId: '31179975',
    name: 'Pickysaurus',
    avatarUrl: DEMO_AVATAR,
    providerType: 'NexusMods',
    email: 'pickysaurus@example.com',
    emailConfirmed: true,
    roles: [{ tenant: 1, role }],
    isSuperAdmin: role === ROLES.superAdministrator,
    // Must stay in sync with seedIntegrations() in api/demo/userData.ts.
    nexusModsUserId: '31179975',
    gitHubUserId: '70154654',
    discordUserId: '298104766976262144',
    steamUserId: null,
    gogUserId: null,
    ownedTenants: [bannerlord],
    availableTenants: [bannerlord],
  };
}
