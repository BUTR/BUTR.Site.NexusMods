import { useUserModsDistributedByOthers } from '@/api/generated/user-mods/user-mods';
import { ModProviderType } from '@/api/generated/model/modProviderType';
import type { PagingOfDistributedByOtherModel } from '@/api/generated/model/pagingOfDistributedByOtherModel';
import { unwrap } from '@/api/http';
import { useDebounced } from '@/lib/useDebounced';
import { pagerFromMetadata, sieveFilters, type SieveFilter } from '@/api/adapters';

/** Providers whose listings can distribute a module id the caller uses. */
export type DistributedProvider = 'NexusModsMod' | 'SteamWorkshopItem';

export interface DistributedRow {
  modId: string;
  name: string;
  moduleIds: string[];
}

export function useDistributedByOthers(args: {
  provider: DistributedProvider;
  search: string;
  page: number;
  pageSize: number;
  // Server-side sort; key is a DistributedByOtherModel property (Name | ProviderModId).
  sort?: { key: string; desc: boolean };
}) {
  // Debounced so the grid refetches once per typing pause.
  const q = useDebounced(args.search.trim());
  // Provider mod ids are numeric; anything else searches the listing name.
  const searchTerm: SieveFilter | null = !q
    ? null
    : /^\d+$/.test(q)
      ? { name: 'ProviderModId', op: '@=', value: q }
      : { name: 'Name', op: '@=*', value: q };
  const sortKey = args.sort?.key ?? 'ProviderModId';
  const query = useUserModsDistributedByOthers(
    {
      provider: ModProviderType[args.provider],
      filters: searchTerm ? sieveFilters([searchTerm]) : null,
      sorts: `${args.sort?.desc ? '-' : ''}${sortKey}`,
      page: args.page,
      'page-size': args.pageSize,
    },
    { query: { placeholderData: (prev) => prev } },
  );

  const paging = query.data ? unwrap<PagingOfDistributedByOtherModel | null>(query.data) : null;
  const rows: DistributedRow[] = (paging?.items ?? []).map((m) => ({
    modId: m.providerModId,
    name: m.name ?? '',
    moduleIds: m.moduleIds,
  }));

  return { query, rows, pager: pagerFromMetadata(paging?.metadata) };
}

export function distributedModUrl(
  provider: DistributedProvider,
  modId: string,
  gameDomain: string,
): string {
  return provider === 'NexusModsMod'
    ? `https://nexusmods.com/${gameDomain}/mods/${modId}`
    : `https://steamcommunity.com/sharedfiles/filedetails/?id=${modId}`;
}
