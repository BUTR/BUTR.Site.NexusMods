import type { ProfileModel } from '@/api/generated/model';
import { ApplicationRole } from '@/api/generated/model/applicationRole';

// camelCase aliases over the generated ApplicationRole enum.
export const ROLES = {
  anonymous: ApplicationRole.anonymous,
  user: ApplicationRole.user,
  moderator: ApplicationRole.moderator,
  administrator: ApplicationRole.administrator,
  superAdministrator: ApplicationRole.superadministrator,
} as const;

export type RoleName = ApplicationRole;

// A global superadmin (profile.isSuperAdmin) outranks any per-tenant role on every tenant.
export function roleForTenant(profile: ProfileModel | null, tenantId: number): RoleName {
  if (!profile) return ROLES.anonymous;
  if (profile.isSuperAdmin) return ROLES.superAdministrator;
  const match = profile.roles.find((r) => Number(r.tenant) === tenantId);
  return (match?.role as RoleName) ?? ROLES.user;
}

export function isAdmin(role: RoleName): boolean {
  return role === ROLES.administrator || role === ROLES.superAdministrator;
}

export function isStaff(role: RoleName): boolean {
  return (
    role === ROLES.administrator || role === ROLES.moderator || role === ROLES.superAdministrator
  );
}

// Gates cross-tenant surfaces such as global Quartz jobs.
export function isSuperAdmin(role: RoleName): boolean {
  return role === ROLES.superAdministrator;
}

export function roleLabel(role: RoleName): string {
  return role;
}
