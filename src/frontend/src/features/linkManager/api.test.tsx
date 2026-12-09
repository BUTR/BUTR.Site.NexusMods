import { describe, it, expect, vi } from 'vitest';
import { renderHook } from '@testing-library/react';

// LinkKind is camelCase and indexes TYPE_META, so server kinds must be mapped rather than cast.
const RESPONSE = {
  data: {
    value: {
      items: [
        {
          type: 'UserMod',
          from: 'u1',
          to: 'm1',
          kind: 'Manual',
          provider: 'NexusModsMod',
          by: 'u9',
          date: '2026-07-01T00:00:00Z',
          fromName: 'User',
          toName: 'Mod',
          byName: 'Staff',
        },
        {
          type: 'UserModule',
          from: 'u2',
          to: 'Bannerlord.Harmony',
          kind: 'Manual',
          provider: null,
          by: 'u9',
          date: '2026-07-02T00:00:00Z',
          fromName: 'User2',
          toName: 'Harmony',
          byName: 'Staff',
        },
        {
          type: 'ModModule',
          from: 'm3',
          to: 'Bannerlord.ButterLib',
          kind: 'Manual',
          provider: 'NexusModsMod',
          by: 'u9',
          date: '2026-07-03T00:00:00Z',
          fromName: 'Mod3',
          toName: 'ButterLib',
          byName: 'Staff',
        },
        // An unknown kind must be skipped rather than rendered as a broken row.
        {
          type: 'SomethingNew',
          from: 'x',
          to: 'y',
          kind: 'Manual',
          provider: null,
          by: 'u9',
          date: '2026-07-04T00:00:00Z',
          fromName: 'x',
          toName: 'y',
          byName: 'Staff',
        },
      ],
      metadata: { currentPage: 1, totalPages: 1, totalCount: 4 },
    },
  },
};

// Spy names must match the generated hooks api.ts imports.
const mutations = vi.hoisted(() => ({
  addModModule: vi.fn(),
  removeModModule: vi.fn(),
  addUserMod: vi.fn(),
  removeUserMod: vi.fn(),
  addUserModule: vi.fn(),
  removeUserModule: vi.fn(),
}));

vi.mock('@/api/generated/link-manager/link-manager', () => ({
  useLinkManagerPaginated: () => ({ data: RESPONSE, isLoading: false, isFetching: false }),
  useLinkManagerAddUserModLink: () => ({ mutate: mutations.addUserMod }),
  useLinkManagerRemoveUserModLink: () => ({ mutate: mutations.removeUserMod }),
}));
vi.mock('@/api/generated/mod-to-module/mod-to-module', () => ({
  useModToModuleAddModToModule: () => ({ mutate: mutations.addModModule }),
  useModToModuleRemoveModFromModule: () => ({ mutate: mutations.removeModModule }),
}));
vi.mock('@/api/generated/nexus-mods-user-to-module/nexus-mods-user-to-module', () => ({
  useNexusModsUserToModuleAddModuleManualLink: () => ({ mutate: mutations.addUserModule }),
  useNexusModsUserToModuleRemoveModuleManualLink: () => ({ mutate: mutations.removeUserModule }),
}));
vi.mock('@tanstack/react-query', async () => {
  const actual =
    await vi.importActual<typeof import('@tanstack/react-query')>('@tanstack/react-query');
  return { ...actual, useQueryClient: () => ({ invalidateQueries: vi.fn() }) };
});

import { useManualLinks, useLinkMutations } from './api';

// The three link families differ in body vs query params and field names; the demo resolver must
// match these shapes exactly.
describe('useLinkMutations request shapes', () => {
  it('sends mod↔module as a body keyed by providerModId and moduleId', () => {
    const { result } = renderHook(() => useLinkMutations());
    result.current.createModModule('NexusModsMod', '2006', 'Bannerlord.Harmony');
    expect(mutations.addModModule.mock.calls[0][0]).toEqual({
      data: { provider: 'NexusModsMod', providerModId: '2006', moduleId: 'Bannerlord.Harmony' },
    });
  });

  it('sends user↔mod as a body carrying the identity type and providerModId', () => {
    const { result } = renderHook(() => useLinkMutations());
    result.current.createUserMod('nexusmods', '31179975', 'NexusModsMod', '2006');
    expect(mutations.addUserMod.mock.calls[0][0]).toEqual({
      data: {
        userIntegrationType: 'NexusMods',
        userId: '31179975',
        provider: 'NexusModsMod',
        providerModId: '2006',
      },
    });
  });

  it('sends user↔module as query params, with no body at all', () => {
    const { result } = renderHook(() => useLinkMutations());
    result.current.createUserModule('github', '70154654', 'Bannerlord.ButterLib');
    const arg = mutations.addUserModule.mock.calls[0][0];
    expect(arg).toEqual({
      params: {
        'user-integration-type': 'GitHub',
        'user-id': '70154654',
        'module-id': 'Bannerlord.ButterLib',
      },
    });
    expect(arg).not.toHaveProperty('data');
  });
});

describe('useManualLinks', () => {
  it('maps the server kinds onto the keys TYPE_META is indexed by', () => {
    const { result } = renderHook(() => useManualLinks());
    expect(result.current.links.map((l) => l.type)).toEqual(['userMod', 'userModule', 'modModule']);
  });

  it('drops a kind it does not recognise instead of emitting an unusable row', () => {
    const { result } = renderHook(() => useManualLinks());
    expect(result.current.links).toHaveLength(3);
    expect(result.current.links.some((l) => String(l.type) === 'SomethingNew')).toBe(false);
  });
});
