import { useMemo, useRef } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import {
  useRoleManagerDirectory,
  useRoleManagerGrants,
  useRoleManagerAddGrant,
  useRoleManagerRemoveGrant,
  useRoleManagerSendTestEmail,
} from '@/api/generated/role-manager/role-manager';
import { IntegrationType } from '@/api/generated/model/integrationType';
import type { ApplicationRole } from '@/api/generated/model/applicationRole';
import type { DirectoryUserModel } from '@/api/generated/model/directoryUserModel';
import type { RoleGrantModel } from '@/api/generated/model/roleGrantModel';
import { unwrap } from '@/api/http';
import { formatUtc } from '@/api/adapters';

// A role attaches to a login identity (Nexus Mods/Steam), never the bare site account, so it
// follows that identity through detach/merge; the account's effective role is the max over its
// identities.

export type RoleName = 'Administrator' | 'Moderator';
export type IdentityScope = 'site' | 'nexusmods' | 'steam' | 'github' | 'discord' | 'gog';

// A role can only be attached to a login-capable identity.
export const LOGIN_SCOPES: readonly IdentityScope[] = ['nexusmods', 'steam'];

// Scope chip to IntegrationType; 'site' is None (search everything / plain site grant).
function scopeIntegrationType(scope: IdentityScope): IntegrationType {
  switch (scope) {
    case 'nexusmods':
      return IntegrationType.NexusMods;
    case 'steam':
      return IntegrationType.Steam;
    case 'github':
      return IntegrationType.GitHub;
    case 'discord':
      return IntegrationType.Discord;
    case 'gog':
      return IntegrationType.GOG;
    default:
      return IntegrationType.None;
  }
}

// Wire IntegrationType name to scope key; badge tokens are lowercase.
export function integrationTypeScope(type: string): IdentityScope {
  const t = type.toLowerCase();
  return (
    (['nexusmods', 'steam', 'github', 'discord', 'gog'] as const).find((x) => x === t) ?? 'site'
  );
}

// ApplicationRole wire values are lowercase ('moderator'); the UI uses display names.
const roleToWire = (role: RoleName): ApplicationRole => role.toLowerCase() as ApplicationRole;
const roleFromWire = (role: string): RoleName =>
  role.toLowerCase() === 'administrator' ? 'Administrator' : 'Moderator';

// The server lets a caller grant or revoke only roles strictly below their own; a super admin
// outranks every grantable role.
const ROLE_RANK: Record<RoleName, number> = { Moderator: 1, Administrator: 2 };
export const GRANTABLE_ROLES: readonly RoleName[] = ['Moderator', 'Administrator'];

export function callerRank(role: ApplicationRole): number {
  switch (role.toLowerCase()) {
    case 'superadministrator':
      return 3;
    case 'administrator':
      return 2;
    case 'moderator':
      return 1;
    default:
      return 0;
  }
}

export const grantableRoles = (caller: ApplicationRole): RoleName[] =>
  GRANTABLE_ROLES.filter((r) => ROLE_RANK[r] < callerRank(caller));

// A user who holds a role at or above the caller's through any identity is a peer or senior.
export const canRevoke = (caller: ApplicationRole, row: GrantRow, all: readonly GrantRow[]) =>
  all.every((g) => g.userId !== row.userId || ROLE_RANK[g.role] < callerRank(caller));

export interface GrantRow {
  userId: string;
  user: string;
  role: RoleName;
  roleWire: ApplicationRole;
  attach: IdentityScope;
  attachWire: string;
  by: string;
  date: string;
}

export function useDirectorySearch(scope: IdentityScope, search: string) {
  const enabled = search.trim().length >= 2;
  const query = useRoleManagerDirectory(
    { search: search.trim(), scope: scopeIntegrationType(scope) },
    { query: { enabled, placeholderData: (prev) => prev } },
  );
  const users: DirectoryUserModel[] =
    enabled && query.data ? (unwrap<DirectoryUserModel[] | null>(query.data) ?? []) : [];
  return { query, users };
}

export function useRoleGrants() {
  const query = useRoleManagerGrants({ query: { placeholderData: (prev) => prev } });
  const rows = useMemo<GrantRow[]>(
    () =>
      (query.data ? (unwrap<RoleGrantModel[] | null>(query.data) ?? []) : []).map((g) => ({
        userId: g.userId,
        user: g.userName,
        role: roleFromWire(g.role),
        roleWire: g.role,
        attach: integrationTypeScope(g.grantedVia),
        attachWire: g.grantedVia,
        by: g.grantedByName ?? '—',
        date: g.grantedAt ? formatUtc(String(g.grantedAt)) : '—',
      })),
    [query.data],
  );
  return { query, rows };
}

export const grantKey = (row: GrantRow) => `${row.userId}:${row.roleWire}:${row.attachWire}`;

export function useGrantMutations() {
  const queryClient = useQueryClient();
  const invalidate = () =>
    queryClient.invalidateQueries({
      predicate: (q) => String(q.queryKey[0]).startsWith('/api/v1/role-manager'),
    });

  // `isPending` lands a render late; the ref stops a second click in the same frame.
  const inFlight = useRef(false);
  // A refused change also refreshes the grants: a 403 usually means the list was stale.
  const release = {
    mutation: {
      onSettled: () => {
        inFlight.current = false;
        void invalidate();
      },
    },
  };
  const addMut = useRoleManagerAddGrant(release);
  const removeMut = useRoleManagerRemoveGrant(release);

  const run = (mutate: () => void) => {
    if (inFlight.current) return;
    inFlight.current = true;
    mutate();
  };
  const done = (onDone?: () => void) => ({ onSuccess: () => onDone?.() });

  return {
    pending: addMut.isPending || removeMut.isPending,
    addGrant: (userId: string, role: RoleName, attach: IdentityScope, onDone?: () => void) =>
      run(() =>
        addMut.mutate(
          { data: { userId, role: roleToWire(role), integration: scopeIntegrationType(attach) } },
          done(onDone),
        ),
      ),
    removeGrant: (row: GrantRow, onDone?: () => void) =>
      run(() =>
        removeMut.mutate(
          {
            data: {
              userId: row.userId,
              integration: scopeIntegrationType(row.attach),
              role: row.roleWire,
            },
          },
          done(onDone),
        ),
      ),
  };
}

export function useSendTestEmail() {
  // The caller reports failures itself.
  const mut = useRoleManagerSendTestEmail({ mutation: { meta: { errorToast: false } } });
  return {
    sending: mut.isPending,
    sendTestEmail: (email: string, onDone?: () => void, onError?: (e: unknown) => void) =>
      mut.mutate(
        { data: { email } },
        { onSuccess: () => onDone?.(), onError: (e) => onError?.(e) },
      ),
  };
}
