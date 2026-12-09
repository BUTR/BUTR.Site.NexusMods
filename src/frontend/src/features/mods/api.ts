import { useQueryClient } from '@tanstack/react-query';
import {
  useUserModsPaginated,
  useUserModsLink,
  useUserModsImport,
  useUserModsUnlink,
  useUserModsAddSource,
  useUserModsRemoveSource,
  useUserModsMerge,
  useUserModsSplit,
  useUserModsRename,
  userModsMergeTargets,
} from '@/api/generated/user-mods/user-mods';
import { ModProviderType } from '@/api/generated/model/modProviderType';
import { ModuleLinkProvenance } from '@/api/generated/model/moduleLinkProvenance';
import type { PagingOfModModel } from '@/api/generated/model/pagingOfModModel';
import type { ModMergeTargetModel } from '@/api/generated/model/modMergeTargetModel';
import { unwrap } from '@/api/http';
import { pagerFromMetadata } from '@/api/adapters';
import type { Mod } from './types';
import type { ModProviderDef } from './providers';

// Mutations key off the modId GUID, never the display key; the server decides the link type.
function providerEnum(provider: string): ModProviderType {
  return ModProviderType[provider as keyof typeof ModProviderType] ?? ModProviderType.None;
}

export function useMods(page: number, pageSize: number) {
  const query = useUserModsPaginated(
    { filters: null, sorts: null, page, 'page-size': pageSize },
    { query: { placeholderData: (prev) => prev } },
  );

  const paging = query.data ? unwrap<PagingOfModModel | null>(query.data) : null;
  const mods: Mod[] = (paging?.items ?? []).map((m) => ({
    key: m.key,
    modId: m.modId,
    name: m.name,
    sources: m.sources,
    modules: m.modules.map((mod) => ({
      id: mod.id,
      prov: mod.prov ?? ModuleLinkProvenance.Auto,
      providers: mod.providers ?? [],
    })),
    sharedWith: m.sharedWith,
    reports: Number(m.reports),
  }));

  return { query, mods, pager: pagerFromMetadata(paging?.metadata) };
}

function useInvalidateMods() {
  const queryClient = useQueryClient();
  return () =>
    queryClient.invalidateQueries({
      predicate: (q) => String(q.queryKey[0]).startsWith('/api/v1/user/mods'),
    });
}

export function useModMutations() {
  const invalidate = useInvalidateMods();
  const linkMut = useUserModsLink();
  const importMut = useUserModsImport();
  const unlinkMut = useUserModsUnlink();
  const addSourceMut = useUserModsAddSource();
  const removeSourceMut = useUserModsRemoveSource();
  const mergeMut = useUserModsMerge();
  const splitMut = useUserModsSplit();
  const renameMut = useUserModsRename();

  // Rejections (e.g. ownership checks) are toasted by the query client's MutationCache.
  const done = (onDone?: () => void) => ({ onSuccess: () => (invalidate(), onDone?.()) });

  return {
    // Provider-agnostic link; the server-side verifier decides ByAPIConfirmation vs ByStaff.
    link: (def: ModProviderDef, id: string, onDone?: () => void) =>
      linkMut.mutate({ provider: providerEnum(def.provider), id }, done(onDone)),
    // Only Steam and Nexus Mods have bulk importers.
    importAll: (def: ModProviderDef, onDone?: () => void): boolean => {
      if (def.provider !== 'SteamWorkshopItem' && def.provider !== 'NexusModsMod') return false;
      importMut.mutate({ provider: providerEnum(def.provider) }, done(onDone));
      return true;
    },
    unlink: (modId: string, onDone?: () => void) => unlinkMut.mutate({ modId }, done(onDone)),
    unlinkPending: unlinkMut.isPending,
    addSource: (modId: string, def: ModProviderDef, id: string, onDone?: () => void) =>
      addSourceMut.mutate({ modId, provider: providerEnum(def.provider), id }, done(onDone)),
    removeSource: (modId: string, provider: string, id: string, onDone?: () => void) =>
      removeSourceMut.mutate({ modId, provider: providerEnum(provider), id }, done(onDone)),
    merge: (modId: string, targetModId: string, onDone?: () => void) =>
      mergeMut.mutate({ modId, targetModId }, done(onDone)),
    split: (modId: string, provider: string, id: string, onDone?: () => void) =>
      splitMut.mutate({ modId, provider: providerEnum(provider), id }, done(onDone)),
    rename: (modId: string, name: string, onDone?: () => void) =>
      renameMut.mutate({ modId, data: { name } }, done(onDone)),
  };
}

export async function fetchMergeTargets(modId: string): Promise<ModMergeTargetModel[]> {
  const res = await userModsMergeTargets(modId);
  return unwrap<ModMergeTargetModel[] | null>(res) ?? [];
}
