import { useModToModuleExposedPaginated } from '@/api/generated/mod-to-module/mod-to-module';
import { useAutocompleteModNames } from '@/api/generated/autocomplete/autocomplete';
import { ModProviderType } from '@/api/generated/model/modProviderType';
import { ModToModuleLinkType } from '@/api/generated/model/modToModuleLinkType';
import type { PagingOfLinkedModulesByModModel } from '@/api/generated/model/pagingOfLinkedModulesByModModel';
import type { ModNameSuggestionModel } from '@/api/generated/model/modNameSuggestionModel';
import { unwrap } from '@/api/http';
import { useDebounced } from '@/lib/useDebounced';
import { formatUtc, pagerFromMetadata, sieveFilters, type SieveFilter } from '@/api/adapters';
import type { Suggestion } from '@/components/app/SearchSuggest';

/** Providers whose listings get module ids exposed by file scanning. */
export type ExposedProvider = 'NexusModsMod' | 'SteamWorkshopItem';

export interface ExposedRow {
  modId: string;
  name: string;
  modules: string[];
  lastLinked: string;
}

export function useExposedMods(args: {
  provider: ExposedProvider;
  search: string;
  page: number;
  pageSize: number;
  // Server-side sort; key is a LinkedModulesByModModel property
  // (Name | ModId | FirstModuleId | LastLinkedAt).
  sort?: { key: string; desc: boolean };
}) {
  // Debounced so the grid refetches once per typing pause.
  const q = useDebounced(args.search.trim());
  // Provider mod ids are numeric; anything else searches the listing name.
  const searchTerm: SieveFilter | null = !q
    ? null
    : /^\d+$/.test(q)
      ? { name: 'ModId', op: '@=', value: q }
      : { name: 'Name', op: '@=*', value: q };
  const sortKey = args.sort?.key ?? 'ModId';
  const query = useModToModuleExposedPaginated(
    {
      'mod-provider-type': ModProviderType[args.provider],
      // Required wire param; the server re-pins it regardless.
      'link-type': ModToModuleLinkType.ByUnverifiedFileExposure,
      filters: searchTerm ? sieveFilters([searchTerm]) : null,
      sorts: `${args.sort?.desc ? '-' : ''}${sortKey}`,
      page: args.page,
      'page-size': args.pageSize,
    },
    { query: { placeholderData: (prev) => prev } },
  );

  const paging = query.data ? unwrap<PagingOfLinkedModulesByModModel | null>(query.data) : null;
  const rows: ExposedRow[] = (paging?.items ?? []).map((m) => ({
    modId: m.modId,
    name: m.name,
    modules: m.modules.map((x) => x.moduleId),
    lastLinked: m.modules.length
      ? formatUtc(
          m.modules
            .map((x) => x.linkedAt)
            .sort()
            .at(-1)!,
        )
      : '',
  }));

  return { query, rows, pager: pagerFromMetadata(paging?.metadata) };
}

// ModPair is encoded "{providerInt}_{modId}"; suggestions are filtered to the active provider tab.
const PAIR_PREFIX: Record<ExposedProvider, string> = {
  NexusModsMod: '1_',
  SteamWorkshopItem: '2_',
};

export function useExposedSuggestions(
  provider: ExposedProvider,
  search: string,
  apply: (name: string) => void,
): Suggestion[] {
  const q = useDebounced(search.trim());
  const enabled = q.length >= 2;
  const query = useAutocompleteModNames({ 'mod-name': q }, { query: { enabled } });

  if (!enabled) return [];
  const mods = query.data ? (unwrap<ModNameSuggestionModel[] | null>(query.data) ?? []) : [];
  return mods
    .filter((m) => m.modPair.startsWith(PAIR_PREFIX[provider]))
    .map((m) => ({ kind: 'Mod', label: m.name, onSelect: () => apply(m.name) }));
}

export function exposedModUrl(
  provider: ExposedProvider,
  modId: string,
  gameDomain: string,
): string {
  return provider === 'NexusModsMod'
    ? `https://nexusmods.com/${gameDomain}/mods/${modId}`
    : `https://steamcommunity.com/sharedfiles/filedetails/?id=${modId}`;
}
