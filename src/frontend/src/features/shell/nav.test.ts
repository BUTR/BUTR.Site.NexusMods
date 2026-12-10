import { describe, it, expect } from 'vitest';
import { routeAllowed, visibleSections } from './nav';
import { ROLES } from '@/lib/auth/roles';

function labels(role: Parameters<typeof visibleSections>[0], authed: boolean) {
  return visibleSections(role, authed).flatMap((s) => s.items.map((i) => i.label));
}

describe('visibleSections', () => {
  it('shows only Localization to anonymous users', () => {
    expect(labels(ROLES.anonymous, false)).toEqual(['Localization']);
  });

  it('shows core + tools to a regular user, but no staff/admin screens', () => {
    const l = labels(ROLES.user, true);
    expect(l).toContain('Crash Reports');
    expect(l).toContain('Mods');
    expect(l).toContain('Top Exception Types');
    expect(l).toContain('Exposed Mods');
    expect(l).not.toContain('Link Manager');
    expect(l).not.toContain('Quartz.NET Manager');
    expect(l).not.toContain('Role Manager');
  });

  it('adds Link Manager for moderators but not admin screens', () => {
    const l = labels(ROLES.moderator, true);
    expect(l).toContain('Link Manager');
    expect(l).not.toContain('Role Manager');
  });

  it('adds admin screens for administrators', () => {
    const l = labels(ROLES.administrator, true);
    expect(l).toContain('Link Manager');
    expect(l).toContain('Quartz.NET Manager');
    expect(l).toContain('Role Manager');
  });

  it('drops empty sections', () => {
    const sections = visibleSections(ROLES.user, true);
    expect(sections.every((s) => s.items.length > 0)).toBe(true);
    expect(sections.find((s) => s.title === 'Administration')).toBeUndefined();
  });
});

describe('routeAllowed', () => {
  it('blocks admin pages for users and moderators', () => {
    expect(routeAllowed('/quartz-manager', ROLES.user, true)).toBe(false);
    expect(routeAllowed('/role-manager', ROLES.moderator, true)).toBe(false);
    expect(routeAllowed('/link-manager', ROLES.user, true)).toBe(false);
  });

  it('allows them for the roles the nav shows them to', () => {
    expect(routeAllowed('/quartz-manager', ROLES.administrator, true)).toBe(true);
    expect(routeAllowed('/role-manager', ROLES.superAdministrator, true)).toBe(true);
    expect(routeAllowed('/link-manager', ROLES.moderator, true)).toBe(true);
  });

  it('leaves pages without a role rule alone', () => {
    expect(routeAllowed('/crash-reports', ROLES.user, true)).toBe(true);
    expect(routeAllowed('/profile', ROLES.user, true)).toBe(true);
    expect(routeAllowed('/statistics/involved-mods', ROLES.user, true)).toBe(true);
  });

  it('does not match a path that only shares a prefix', () => {
    expect(routeAllowed('/role-manager-x', ROLES.user, true)).toBe(true);
    expect(routeAllowed('/role-manager/sub', ROLES.user, true)).toBe(false);
  });
});
