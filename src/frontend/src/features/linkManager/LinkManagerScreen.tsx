import { useCallback, useMemo, useState, type ReactNode } from 'react';
import type { ColumnDef } from '@tanstack/react-table';
import type { ManualLink, LinkKind } from '@/features/linkManager/types';
import type { ModProviderType } from '@/api/generated/model/modProviderType';
import { useManualLinks, useLinkMutations } from '@/features/linkManager/api';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Badge, ProviderBadge } from '@/components/app/Badge';
import { providerLabel } from '@/components/app/badgeTokens';
import { Button } from '@/components/app/Button';
import { RefreshButton } from '@/components/app/RefreshButton';
import { TextInput } from '@/components/app/TextInput';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { DataGrid } from '@/components/app/DataGrid';
import { Pager } from '@/components/app/Pager';
import { readSettings } from '@/lib/settings';
import { useToast } from '@/components/app/toast';
import { cn } from '@/lib/cn';

const LINK_TYPES: { value: LinkKind; label: string }[] = [
  { value: 'userMod', label: 'User ↔ Mod Id' },
  { value: 'userModule', label: 'User ↔ Module Id' },
  { value: 'modModule', label: 'Mod Id ↔ Module Id' },
];

type IdentityProvider = 'site' | 'nexusmods' | 'steam' | 'github' | 'discord' | 'gog';
const IDENTITY_PROVIDERS: { value: IdentityProvider; label: string }[] = [
  { value: 'site', label: 'Site' },
  { value: 'nexusmods', label: 'Nexus Mods' },
  { value: 'steam', label: 'Steam' },
  { value: 'github', label: 'GitHub' },
  { value: 'discord', label: 'Discord' },
  { value: 'gog', label: 'GOG' },
];

type ModProvider = Exclude<ModProviderType, 'None'>;
const MOD_PROVIDERS: { value: ModProvider; label: string }[] = (
  ['NexusModsMod', 'SteamWorkshopItem', 'GitHubRepository'] as const
).map((value) => ({ value, label: providerLabel(value) }));

const TYPE_META: Record<
  LinkKind,
  {
    fromLabel: string;
    toLabel: string;
    fromPh: string;
    toPh: string;
    enumType: string;
    badgeKey: string;
    badgeLabel: string;
  }
> = {
  userMod: {
    fromLabel: 'User',
    toLabel: 'Mod Id',
    fromPh: 'User id for the chosen identity',
    toPh: 'Provider mod id (e.g. 2006 or owner/repo)',
    enumType: 'AppUserToModLinkType.ByStaff',
    badgeKey: 'byapi',
    badgeLabel: 'User ↔ Mod',
  },
  userModule: {
    fromLabel: 'User',
    toLabel: 'Module Id',
    fromPh: 'User handle (e.g. BUTR)',
    toPh: 'Module Id (e.g. Bannerlord.Harmony)',
    enumType: 'AppUserToModuleLinkType.ByStaff',
    badgeKey: 'bystaff',
    badgeLabel: 'User ↔ Module',
  },
  modModule: {
    fromLabel: 'Mod Id',
    toLabel: 'Module Id',
    fromPh: 'Provider mod id (e.g. 2006 or owner/repo)',
    toPh: 'Module Id (e.g. Bannerlord.UIExtenderEx)',
    enumType: 'ModToModuleLinkType.ByStaff',
    badgeKey: 'byowner',
    badgeLabel: 'Mod ↔ Module',
  },
};

const involvesUser = (t: LinkKind) => t === 'userMod' || t === 'userModule';
const involvesModProvider = (t: LinkKind) => t === 'userMod' || t === 'modModule';

// 'AppUserToModLinkType.ByStaff' -> 'ByStaff'
const shortKind = (kind: string) => kind.split('.').pop() ?? kind;

function Chip({
  active,
  disabled,
  onClick,
  children,
}: {
  active: boolean;
  disabled?: boolean;
  onClick: () => void;
  children: ReactNode;
}) {
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={onClick}
      className={cn(
        'rounded-pill border px-2.5 py-1 text-[12px] font-medium transition-colors disabled:cursor-not-allowed disabled:opacity-40',
        active ? 'border-gold bg-goldbg text-gold-tx' : 'border-bd3 bg-sf text-tx2 hover:bg-hl',
      )}
    >
      {children}
    </button>
  );
}

export function LinkManagerScreen() {
  const toast = useToast();

  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(() => readSettings().defaultPageSize);
  const { links: rows, query: linksQuery, pager } = useManualLinks(page, pageSize);
  const clampedPage = Math.min(page, pager.pageCount);
  // Removing the last row of the last page would otherwise leave an empty page.
  if (linksQuery.isSuccess && !linksQuery.isPlaceholderData && page > pager.pageCount) {
    setPage(pager.pageCount);
  }
  const mutations = useLinkMutations();
  const [linkType, setLinkType] = useState<LinkKind>('userMod');
  const [identity, setIdentity] = useState<IdentityProvider>('site');
  const [modProvider, setModProvider] = useState<ModProvider>('NexusModsMod');
  const [fromValue, setFromValue] = useState('');
  const [toValue, setToValue] = useState('');

  const meta = TYPE_META[linkType];

  const createLink = () => {
    const from = fromValue.trim();
    const to = toValue.trim();
    if (!from || !to) {
      toast.show('Both link ends are required.', 'error');
      return;
    }
    const onDone = () => {
      setFromValue('');
      setToValue('');
      toast.show(`${meta.badgeLabel} link created.`, 'success');
    };
    if (linkType === 'modModule') {
      mutations.createModModule(modProvider, from, to, onDone);
      return;
    }
    if (linkType === 'userModule') {
      mutations.createUserModule(identity, from, to, onDone);
      return;
    }
    mutations.createUserMod(identity, from, modProvider, to, onDone);
  };

  const removeLink = useCallback(
    (row: ManualLink) => {
      const onDone = () => toast.show('Link removed.', 'info');
      if (row.type === 'modModule')
        mutations.removeModModule(row.provider ?? '', row.from, row.to, onDone);
      else if (row.type === 'userModule') mutations.removeUserModule(row.from, row.to, onDone);
      else mutations.removeUserMod(row.from, row.to, row.kind, row.provider, onDone);
    },
    [mutations, toast],
  );

  const columns = useMemo<ColumnDef<ManualLink, unknown>[]>(
    () => [
      {
        id: 'type',
        header: 'Type',
        cell: ({ row }) => {
          const m = TYPE_META[row.original.type];
          return <Badge tokenKey={m.badgeKey}>{m.badgeLabel}</Badge>;
        },
      },
      {
        id: 'link',
        header: 'Link',
        cell: ({ row }) => {
          const { type, from, to, fromName, toName, provider } = row.original;
          const end = (name: string | null | undefined, id: string, cls: string) =>
            name ? (
              <span className={cls} title={id}>
                {name}
              </span>
            ) : (
              <span className={`font-mono ${cls}`}>{id}</span>
            );
          // modModule rows show the mod provider; user rows show the integration, or "Site".
          const fromPill = type === 'modModule' ? provider : (provider ?? 'Site');
          return (
            <span className="inline-flex flex-wrap items-center gap-1.5 text-[13px]">
              {fromPill && <ProviderBadge provider={fromPill} />}
              {end(fromName, from, 'text-gold-tx')}
              <span className="mx-1 text-tx3">→</span>
              {end(toName, to, 'text-tx1')}
            </span>
          );
        },
      },
      {
        id: 'grantedBy',
        header: 'Granted by',
        cell: ({ row }) => (
          <span className="text-[13px]">
            {row.original.byName || '—'}{' '}
            <span className="text-tx3">· {shortKind(row.original.kind)}</span>
          </span>
        ),
      },
      {
        accessorKey: 'date',
        header: 'Date',
        cell: ({ getValue }) => (
          <span className="whitespace-nowrap font-mono tabular-nums text-tx3">
            {getValue<string>()}
          </span>
        ),
      },
      {
        id: 'remove',
        header: '',
        cell: ({ row }) => (
          <Button variant="danger" onClick={() => removeLink(row.original)}>
            Remove
          </Button>
        ),
      },
    ],
    [removeLink],
  );

  return (
    <div className="pb-6">
      <PageHeader
        title="Link Manager"
        subtitle={
          <span className="inline-flex items-center gap-2">
            Manage manual ownership and module links
            <Badge tokenKey="bystaff">Staff</Badge>
          </span>
        }
      />

      <div className="space-y-3 px-6 py-2">
        <Card>
          <CardHeader>
            <CardTitle>How access resolves</CardTitle>
          </CardHeader>
          <CardBody>
            <div className="flex flex-wrap items-center gap-2">
              {['User', 'Mod Id', 'Module Id', 'Crash report'].map((label, i, arr) => (
                <span key={label} className="inline-flex items-center gap-2">
                  <span className="rounded-pill bg-goldbg px-2.5 py-1 text-[12px] font-medium text-gold-tx">
                    {label}
                  </span>
                  {i < arr.length - 1 && <span className="text-tx3">→</span>}
                </span>
              ))}
            </div>
            <p className="mt-3 text-[13px] leading-relaxed text-tx3">
              A user reaches a crash report by owning a Mod Id, which resolves to one or more Module
              Ids. Ownership is normally established automatically from a mod file's manifest{' '}
              <span className="font-mono text-tx2">Url</span> tag or the provider's author-url, but
              staff can add manual links here when auto-resolution is missing or wrong.
            </p>
          </CardBody>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>New link</CardTitle>
          </CardHeader>
          <CardBody className="space-y-4">
            <SegmentedControl segments={LINK_TYPES} value={linkType} onChange={setLinkType} />

            {involvesUser(linkType) && (
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-[12px] font-medium text-tx3">User identity:</span>
                {IDENTITY_PROVIDERS.map((p) => (
                  <Chip
                    key={p.value}
                    active={identity === p.value}
                    onClick={() => setIdentity(p.value)}
                  >
                    {p.label}
                  </Chip>
                ))}
              </div>
            )}

            {involvesModProvider(linkType) && (
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-[12px] font-medium text-tx3">Mod provider:</span>
                {MOD_PROVIDERS.map((p) => (
                  <Chip
                    key={p.value}
                    active={modProvider === p.value}
                    onClick={() => setModProvider(p.value)}
                  >
                    {p.label}
                  </Chip>
                ))}
              </div>
            )}

            <div className="flex flex-wrap items-end gap-3">
              <label className="flex flex-col gap-1">
                <span className="text-[12px] font-medium text-tx3">{meta.fromLabel}</span>
                <TextInput
                  mono
                  value={fromValue}
                  onChange={(e) => setFromValue(e.target.value)}
                  placeholder={meta.fromPh}
                  className="w-64"
                />
              </label>
              <span className="pb-2 text-tx3">→</span>
              <label className="flex flex-col gap-1">
                <span className="text-[12px] font-medium text-tx3">{meta.toLabel}</span>
                <TextInput
                  mono
                  value={toValue}
                  onChange={(e) => setToValue(e.target.value)}
                  placeholder={meta.toPh}
                  className="w-64"
                />
              </label>
              <Button variant="primary" onClick={createLink}>
                Create link
              </Button>
            </div>
          </CardBody>
        </Card>

        <Card>
          <CardHeader
            actions={
              <RefreshButton onClick={() => linksQuery.refetch()} busy={linksQuery.isFetching} />
            }
          >
            <CardTitle>{pager.total.toLocaleString()} active</CardTitle>
          </CardHeader>
          <DataGrid
            columns={columns}
            data={rows}
            loading={linksQuery.isLoading}
            error={linksQuery.error}
            onRetry={() => void linksQuery.refetch()}
            empty="No manual links."
          />
          <div className="border-t border-bd2">
            <Pager
              page={clampedPage}
              pageCount={pager.pageCount}
              pageSize={pageSize}
              rangeLabel={`${pager.total === 0 ? 0 : (clampedPage - 1) * pageSize + 1}–${Math.min(clampedPage * pageSize, pager.total)} of ${pager.total.toLocaleString()}`}
              onPage={setPage}
              onPageSize={(s) => {
                setPageSize(s);
                setPage(1);
              }}
            />
          </div>
        </Card>
      </div>
    </div>
  );
}
