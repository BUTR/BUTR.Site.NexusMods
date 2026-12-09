import { describe, it, expect, beforeEach } from 'vitest';
import { demoToken, demoRole, getToken, setToken, isDemo, clearToken } from './token';
import { makeDemoProfile } from './demoProfile';
import { roleForTenant, ROLES } from './roles';

// The demo role must survive a reload: bootstrap rebuilds the profile from the stored token alone.
describe('demo token', () => {
  beforeEach(() => clearToken());

  it('round-trips the chosen role through storage', () => {
    setToken(demoToken(ROLES.administrator));

    const stored = getToken();
    expect(isDemo(stored)).toBe(true);
    expect(demoRole(stored)).toBe(ROLES.administrator);
  });

  it('rebuilds a staff profile at that role on reload', () => {
    setToken(demoToken(ROLES.moderator));

    // Mirrors AuthContext's hydrate path for a stored demo token.
    const profile = makeDemoProfile(demoRole(getToken()));
    expect(roleForTenant(profile, 1)).toBe(ROLES.moderator);
  });

  it('reads a superadministrator token back as a global superadmin', () => {
    setToken(demoToken(ROLES.superAdministrator));

    const profile = makeDemoProfile(demoRole(getToken()));
    expect(profile.isSuperAdmin).toBe(true);
    expect(roleForTenant(profile, 1)).toBe(ROLES.superAdministrator);
  });

  it('falls back to user for a token carrying nothing usable', () => {
    // Hand-edited entries or a real session's JWT must not be read as a role.
    expect(demoRole({ type: 'demo', value: '' })).toBe(ROLES.user);
    expect(demoRole({ type: 'demo', value: 'root' })).toBe(ROLES.user);
    expect(demoRole(null)).toBe(ROLES.user);
    expect(demoRole({ type: 'nexusmods', value: ROLES.administrator })).toBe(ROLES.user);
  });
});
