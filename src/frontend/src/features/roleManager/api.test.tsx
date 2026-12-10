import { describe, expect, it, vi } from 'vitest';
import { renderHook, act } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ReactNode } from 'react';

const mocks = vi.hoisted(() => ({
  addMutate: vi.fn(),
  removeMutate: vi.fn(),
  onSettled: [] as (() => void)[],
}));

vi.mock('@/api/generated/role-manager/role-manager', () => ({
  useRoleManagerDirectory: vi.fn(),
  useRoleManagerGrants: vi.fn(),
  useRoleManagerSendTestEmail: vi.fn(),
  useRoleManagerAddGrant: (opts: { mutation: { onSettled: () => void } }) => {
    mocks.onSettled.push(opts.mutation.onSettled);
    return { mutate: mocks.addMutate, isPending: false };
  },
  useRoleManagerRemoveGrant: (opts: { mutation: { onSettled: () => void } }) => {
    mocks.onSettled.push(opts.mutation.onSettled);
    return { mutate: mocks.removeMutate, isPending: false };
  },
}));

import { ApplicationRole } from '@/api/generated/model/applicationRole';
import { useGrantMutations, grantableRoles, canRevoke, type GrantRow } from './api';

const row: GrantRow = {
  userId: 'u1',
  user: 'Someone',
  role: 'Moderator',
  roleWire: 'moderator',
  attach: 'nexusmods',
  attachWire: 'NexusMods',
  by: 'admin',
  date: '2026-01-01 00:00',
};

function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={new QueryClient()}>{children}</QueryClientProvider>;
}

describe('useGrantMutations', () => {
  it('sends one mutation for a double click and allows the next once it settles', () => {
    const { result } = renderHook(() => useGrantMutations(), { wrapper });

    act(() => {
      result.current.removeGrant(row);
      result.current.removeGrant(row);
      result.current.addGrant('u1', 'Moderator', 'nexusmods');
    });
    expect(mocks.removeMutate).toHaveBeenCalledTimes(1);
    expect(mocks.addMutate).not.toHaveBeenCalled();

    act(() => mocks.onSettled.at(-1)!());
    act(() => result.current.addGrant('u1', 'Moderator', 'nexusmods'));
    expect(mocks.addMutate).toHaveBeenCalledTimes(1);
  });
});

describe('role grant rules', () => {
  const grant = (userId: string, role: 'Administrator' | 'Moderator'): GrantRow => ({
    ...row,
    userId,
    role,
    roleWire: role.toLowerCase() as GrantRow['roleWire'],
  });

  it('offers only roles strictly below the caller', () => {
    expect(grantableRoles(ApplicationRole.superadministrator)).toEqual([
      'Moderator',
      'Administrator',
    ]);
    expect(grantableRoles(ApplicationRole.administrator)).toEqual(['Moderator']);
    expect(grantableRoles(ApplicationRole.moderator)).toEqual([]);
  });

  it('hides revoke on peers, including a peer reached through another grant', () => {
    const mod = grant('m', 'Moderator');
    const peerMod = grant('p', 'Moderator');
    const peerAdmin = grant('p', 'Administrator');
    const all = [mod, peerMod, peerAdmin];
    expect(canRevoke(ApplicationRole.administrator, mod, all)).toBe(true);
    expect(canRevoke(ApplicationRole.administrator, peerMod, all)).toBe(false);
    expect(canRevoke(ApplicationRole.administrator, peerAdmin, all)).toBe(false);
    expect(canRevoke(ApplicationRole.superadministrator, peerAdmin, all)).toBe(true);
  });
});
