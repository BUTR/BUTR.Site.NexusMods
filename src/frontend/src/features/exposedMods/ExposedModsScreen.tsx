import { ExternalLink } from 'lucide-react';
import { useMemo, useState } from 'react';
import type { ColumnDef } from '@tanstack/react-table';
import { useAuth } from '@/lib/auth/AuthContext';
import { TENANTS } from '@/lib/tenant';
import { readSettings } from '@/lib/settings';
import {
  useExposedMods,
  useExposedSuggestions,
  exposedModUrl,
  type ExposedProvider,
  type ExposedRow,
} from './api';
import { PageHeader } from '@/components/app/PageHeader';
import { RefreshButton } from '@/components/app/RefreshButton';
import { SearchSuggest } from '@/components/app/SearchSuggest';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { DataGrid, type SortState } from '@/components/app/DataGrid';
import { Pager } from '@/components/app/Pager';

const PROVIDERS: { value: ExposedProvider; label: string }[] = [
  { value: 'NexusModsMod', label: 'Nexus Mods' },
  { value: 'SteamWorkshopItem', label: 'Steam Workshop' },
];

export function ExposedModsScreen() {
  const { tenantId } = useAuth();

  const [provider, setProvider] = useState<ExposedProvider>('NexusModsMod');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(() => readSettings().defaultPageSize);
  const [sort, setSort] = useState<SortState>({ key: 'ModId', desc: false });

  // Reset paging/filters when the tenant changes (adjust-state-during-render).
  const [loadedTenant, setLoadedTenant] = useState(tenantId);
  if (tenantId !== loadedTenant) {
    setLoadedTenant(tenantId);
    setSearch('');
    setPage(1);
  }

  // Toggle asc/desc on the same column, else switch to it (ascending first). Resets to page 1.
  const onSort = (key: string) => {
    setSort((s) => (s.key === key ? { key, desc: !s.desc } : { key, desc: false }));
    setPage(1);
  };

  const { query, rows, pager } = useExposedMods({ provider, search, page, pageSize, sort });
  const suggestions = useExposedSuggestions(provider, search, (name) => {
    setSearch(name);
    setPage(1);
  });
  const gameDomain = TENANTS[tenantId]?.gameDomain ?? '';

  const pageCount = pager.pageCount;
  const clampedPage = Math.min(page, pageCount);

  const columns = useMemo<ColumnDef<ExposedRow, unknown>[]>(
    () => [
      {
        accessorKey: 'name',
        header: 'Name',
        meta: { sortKey: 'Name' },
        cell: ({ row }) =>
          row.original.name ? (
            <span className="text-tx1">{row.original.name}</span>
          ) : (
            <span className="text-tx4">—</span>
          ),
      },
      {
        accessorKey: 'modId',
        header: 'Mod',
        meta: { sortKey: 'ModId' },
        cell: ({ getValue }) => {
          const id = getValue<string>();
          return (
            <a
              href={exposedModUrl(provider, id, gameDomain)}
              target="_blank"
              rel="noreferrer"
              className="inline-flex items-center gap-1 font-mono text-gold-tx hover:underline"
            >
              {id}
              <ExternalLink size={12} />
            </a>
          );
        },
      },
      {
        accessorKey: 'modules',
        header: 'Module ids',
        meta: { sortKey: 'FirstModuleId' },
        cell: ({ getValue }) => (
          <span className="font-mono text-gold-tx">{getValue<string[]>().join(', ')}</span>
        ),
      },
      {
        accessorKey: 'lastLinked',
        header: 'Last updated',
        meta: { sortKey: 'LastLinkedAt' },
        cell: ({ getValue }) => (
          <span className="whitespace-nowrap font-mono tabular-nums text-tx3">
            {getValue<string>()}
          </span>
        ),
      },
    ],
    [provider, gameDomain],
  );

  return (
    <div className="pb-6">
      <PageHeader
        title="Exposed Mods"
        subtitle="Mods whose module ids were discovered from uploaded files"
        actions={<RefreshButton onClick={() => query.refetch()} busy={query.isFetching} />}
      />

      <div className="flex flex-wrap items-center gap-2 px-6 py-2">
        <SegmentedControl
          segments={PROVIDERS}
          value={provider}
          onChange={(p) => {
            setProvider(p);
            setPage(1);
          }}
        />
        <SearchSuggest
          value={search}
          onChange={(v) => {
            setSearch(v);
            setPage(1);
          }}
          suggestions={suggestions}
          placeholder="Search by name or mod id…"
        />
      </div>

      <div className="mx-6 mt-2 overflow-hidden rounded-card border border-bd1 bg-sf">
        <DataGrid
          columns={columns}
          data={rows}
          sort={sort}
          onSortChange={onSort}
          loading={query.isLoading}
          error={query.error}
          onRetry={() => void query.refetch()}
          empty="No exposed mods match."
        />
        <div className="border-t border-bd2">
          <Pager
            page={clampedPage}
            pageCount={pageCount}
            pageSize={pageSize}
            rangeLabel={`${pager.total === 0 ? 0 : (clampedPage - 1) * pageSize + 1}–${Math.min(clampedPage * pageSize, pager.total)} of ${pager.total.toLocaleString()}`}
            onPage={setPage}
            onPageSize={(s) => {
              setPageSize(s);
              setPage(1);
            }}
          />
        </div>
      </div>
    </div>
  );
}
