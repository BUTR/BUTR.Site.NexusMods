import { ExternalLink } from 'lucide-react';
import { useMemo, useState } from 'react';
import type { ColumnDef } from '@tanstack/react-table';
import { useAuth } from '@/lib/auth/AuthContext';
import { TENANTS } from '@/lib/tenant';
import { readSettings } from '@/lib/settings';
import {
  useDistributedByOthers,
  distributedModUrl,
  type DistributedProvider,
  type DistributedRow,
} from './api';
import { PageHeader } from '@/components/app/PageHeader';
import { RefreshButton } from '@/components/app/RefreshButton';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { DataGrid, type SortState } from '@/components/app/DataGrid';
import { Pager } from '@/components/app/Pager';

const PROVIDERS: { value: DistributedProvider; label: string }[] = [
  { value: 'NexusModsMod', label: 'Nexus Mods' },
  { value: 'SteamWorkshopItem', label: 'Steam Workshop' },
];

export function DistributedByOthersScreen() {
  const { tenantId } = useAuth();

  const [provider, setProvider] = useState<DistributedProvider>('NexusModsMod');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(() => readSettings().defaultPageSize);
  const [sort, setSort] = useState<SortState>({ key: 'ProviderModId', desc: false });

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

  const { query, rows, pager } = useDistributedByOthers({ provider, search, page, pageSize, sort });
  const gameDomain = TENANTS[tenantId]?.gameDomain ?? '';

  const pageCount = pager.pageCount;
  const clampedPage = Math.min(page, pageCount);

  const columns = useMemo<ColumnDef<DistributedRow, unknown>[]>(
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
        meta: { sortKey: 'ProviderModId' },
        cell: ({ getValue }) => {
          const id = getValue<string>();
          return (
            <a
              href={distributedModUrl(provider, id, gameDomain)}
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
        accessorKey: 'moduleIds',
        header: 'Module ids you use',
        cell: ({ getValue }) => (
          <span className="font-mono text-gold-tx">{getValue<string[]>().join(', ')}</span>
        ),
      },
    ],
    [provider, gameDomain],
  );

  return (
    <div className="pb-6">
      <PageHeader
        title="Distributed by Others"
        subtitle="Nexus Mods mods and Steam Workshop items by other authors that distribute a module id you use"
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
          empty="No other authors distribute a module id you use."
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
