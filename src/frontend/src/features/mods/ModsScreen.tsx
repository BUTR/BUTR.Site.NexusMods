import { Bug, ChevronDown, ExternalLink, Merge, Pencil, Split, X } from 'lucide-react';
import { useCallback, useMemo, useState } from 'react';
import type { ColumnDef } from '@tanstack/react-table';
import { useNavigate } from '@tanstack/react-router';
import type { Mod, ModSource } from './types';
import {
  MOD_PROVIDERS,
  providerAvailable,
  providerPlaceholder,
  sourceUrl,
  type ModProviderDef,
} from './providers';
import { useMods, useModMutations, fetchMergeTargets } from './api';
import { useLinkedIntegrations } from '@/features/integrations/api';
import type { ModMergeTargetModel } from '@/api/generated/model/modMergeTargetModel';
import { PageHeader } from '@/components/app/PageHeader';
import { DataGrid } from '@/components/app/DataGrid';
import { Button } from '@/components/app/Button';
import { RefreshButton } from '@/components/app/RefreshButton';
import { TextInput } from '@/components/app/TextInput';
import { Dropdown } from '@/components/app/Dropdown';
import { Pager } from '@/components/app/Pager';
import { ProviderBadge, LinkTypeBadge, ProvenanceBadge } from '@/components/app/Badge';
import { ConfirmPanel } from '@/components/app/ConfirmPanel';
import { UserText } from '@/components/app/UserText';
import { useToast } from '@/components/app/toast';
import { apiErrorMessage } from '@/api/http';
import { readSettings } from '@/lib/settings';
import { useAuth } from '@/lib/auth/AuthContext';
import { LinkModCard } from './LinkModCard';

// ModName.MaxLength on the server.
const MOD_NAME_MAX_LENGTH = 512;

// Mirrors GetModMergeTargetsQueryHandler: targets are mods you own by API confirmation, and a mod
// keeps at most one Nexus Mods and one GitHub listing.
const NO_MERGE_TARGETS =
  'None of your other mods can take this one: merge targets must be mods you own (API-confirmed), and a mod can hold only one Nexus Mods and one GitHub listing.';

// Fetches on first open; under pagination the loaded grid page is not a complete target list.
function MergeMenu({
  mod,
  otherModsExist,
  onMerge,
}: {
  mod: Mod;
  otherModsExist: boolean;
  onMerge: (targetModId: string) => void;
}) {
  const [targets, setTargets] = useState<ModMergeTargetModel[] | null>(null);
  const [failed, setFailed] = useState<string | null>(null);
  const load = () => {
    if (targets !== null) return;
    setFailed(null);
    fetchMergeTargets(mod.modId)
      .then(setTargets)
      .catch((e: unknown) => setFailed(apiErrorMessage(e, 'Could not load merge targets.')));
  };
  const note = (label: string) => [
    {
      label: <span className="block whitespace-normal text-[12px] text-tx1">{label}</span>,
      onSelect: () => {},
      disabled: true,
    },
  ];
  return (
    <Dropdown
      align="right"
      width={280}
      trigger={({ toggle }) => (
        <Button
          onClick={() => {
            load();
            toggle();
          }}
        >
          <Merge size={14} />
          Merge
          <ChevronDown size={14} className="text-tx4" />
        </Button>
      )}
      items={
        failed
          ? note(failed)
          : targets === null
            ? [{ label: 'Loading…', onSelect: () => {}, disabled: true }]
            : targets.length
              ? targets.map((t) => ({
                  // Providers keep same-named mods across providers distinguishable.
                  label: (
                    <span className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="flex min-w-0 items-baseline gap-1">
                        Merge into <UserText>{t.name}</UserText>
                      </span>
                      {(t.providers ?? []).map((p) => (
                        <ProviderBadge key={p} provider={p} />
                      ))}
                    </span>
                  ),
                  onSelect: () => onMerge(t.modId),
                }))
              : note(otherModsExist ? NO_MERGE_TARGETS : 'You have no other mods to merge into.')
      }
    />
  );
}

export function ModsScreen() {
  const toast = useToast();
  const navigate = useNavigate();

  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(() => readSettings().defaultPageSize);
  const { mods, pager, query } = useMods(page, pageSize);
  const mutations = useModMutations();

  const [addSourceFor, setAddSourceFor] = useState<string | null>(null);
  const [addProvider, setAddProvider] = useState<ModProviderDef>(MOD_PROVIDERS[0]);
  const [addUrl, setAddUrl] = useState('');

  const [renamingMod, setRenamingMod] = useState<string | null>(null);
  const [renameValue, setRenameValue] = useState('');
  const [unlinkConfirm, setUnlinkConfirm] = useState<string | null>(null);

  // Open editors and the page belong to the previous tenant's mods (adjust-state-during-render).
  const { tenantId } = useAuth();
  const [loadedTenant, setLoadedTenant] = useState(tenantId);
  if (tenantId !== loadedTenant) {
    setLoadedTenant(tenantId);
    setPage(1);
    setAddSourceFor(null);
    setRenamingMod(null);
    setUnlinkConfirm(null);
  }

  // Read from the API; the JWT-baked profile goes stale once an integration is linked/unlinked.
  const { byType } = useLinkedIntegrations(true);
  const linked = useMemo(
    () => ({
      nexusMods: byType.has('NexusMods'),
      steam: byType.has('Steam'),
      github: byType.has('GitHub'),
    }),
    [byType],
  );

  // A provider is selectable only if its account is linked (the verifier needs it) and it is not
  // already a source.
  const providerOptions = useCallback(
    (mod: Mod) =>
      MOD_PROVIDERS.map((p) => ({
        def: p,
        disabledReason:
          !p.allowsMultiple && mod.sources.some((s) => s.provider === p.provider)
            ? 'already a source'
            : !providerAvailable(p, linked)
              ? 'account not linked'
              : null,
      })),
    [linked],
  );

  const linkMod = (def: ModProviderDef, id: string) => {
    mutations.link(def, id, () => toast.show(`Linked ${def.label} ${id}`, 'success'));
  };

  const importAll = (def: ModProviderDef) => {
    const started = mutations.importAll(def, () =>
      toast.show(`Imported your ${def.label} mods (API-confirmed)`, 'success'),
    );
    if (!started) toast.show(`${def.label} import isn't available yet`, 'info');
  };

  const addSource = useCallback(
    (mod: Mod, def: ModProviderDef, id: string) => {
      mutations.addSource(mod.modId, def, id, () => {
        setAddSourceFor(null);
        setAddUrl('');
        toast.show('Source added', 'success');
      });
    },
    [mutations, toast],
  );

  const removeSource = useCallback(
    (mod: Mod, src: ModSource) => {
      mutations.removeSource(mod.modId, src.provider, src.id, () =>
        toast.show('Source removed', 'info'),
      );
    },
    [mutations, toast],
  );

  const splitSource = useCallback(
    (mod: Mod, src: ModSource) => {
      mutations.split(mod.modId, src.provider, src.id, () =>
        toast.show('Listing split into a new mod', 'success'),
      );
    },
    [mutations, toast],
  );

  const merge = useCallback(
    (source: Mod, targetModId: string) => {
      mutations.merge(source.modId, targetModId, () => toast.show('Mods merged', 'success'));
    },
    [mutations, toast],
  );

  const startRename = (mod: Mod) => {
    setRenamingMod(mod.key);
    setRenameValue(mod.name);
  };

  const saveRename = useCallback(
    (mod: Mod) => {
      const name = renameValue.trim();
      if (!name) {
        toast.show('Name cannot be empty', 'error');
        return;
      }
      mutations.rename(mod.modId, name, () => {
        setRenamingMod(null);
        toast.show('Mod renamed', 'success');
      });
    },
    [mutations, renameValue, toast],
  );

  const unlinking = mutations.unlinkPending;
  const unlink = useCallback(
    (mod: Mod) => {
      if (unlinking) return;
      mutations.unlink(mod.modId, () => {
        setUnlinkConfirm(null);
        toast.show(`Unlinked “${mod.name}”`, 'success');
      });
    },
    [mutations, toast, unlinking],
  );

  const columns = useMemo<ColumnDef<Mod, unknown>[]>(
    () => [
      {
        id: 'mod',
        header: 'Mod',
        cell: ({ row }) => {
          const mod = row.original;
          return renamingMod === mod.key ? (
            <div className="flex items-center gap-1">
              <TextInput
                className="w-44 py-1"
                autoFocus
                aria-label="Mod name"
                maxLength={MOD_NAME_MAX_LENGTH}
                value={renameValue}
                onChange={(e) => setRenameValue(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') saveRename(mod);
                  if (e.key === 'Escape') setRenamingMod(null);
                }}
              />
              <Button variant="primary" onClick={() => saveRename(mod)}>
                Save
              </Button>
              <Button variant="ghost" onClick={() => setRenamingMod(null)}>
                Cancel
              </Button>
            </div>
          ) : (
            <div className="max-w-[320px] min-w-0">
              <div className="flex min-w-0 items-center gap-1.5">
                <UserText className="font-medium text-tx1">{mod.name}</UserText>
                <button
                  type="button"
                  title={`Rename ${mod.name}`}
                  aria-label={`Rename ${mod.name}`}
                  onClick={() => startRename(mod)}
                  className="flex h-5 w-5 shrink-0 items-center justify-center rounded-[4px] text-tx4 transition-colors hover:bg-hl hover:text-tx1"
                >
                  <Pencil size={12} />
                </button>
              </div>
              <div className="font-mono text-[12px] text-tx4">{mod.key}</div>
            </div>
          );
        },
      },
      {
        id: 'sources',
        header: 'Sources',
        cell: ({ row }) => {
          const mod = row.original;
          return (
            <div className="flex flex-col gap-1">
              {mod.sources.map((s, i) => {
                const url = sourceUrl(s.provider, s.id, s.name);
                return (
                  <div key={i} className="flex flex-wrap items-center gap-1.5">
                    <ProviderBadge provider={s.provider} />
                    {url ? (
                      <a
                        href={url}
                        target="_blank"
                        rel="noopener noreferrer"
                        title={s.id}
                        className="inline-flex min-w-0 max-w-[280px] items-center gap-1 text-[12px] text-gold-tx hover:underline"
                      >
                        <UserText title={null}>{s.name || s.id}</UserText>
                        <ExternalLink size={12} className="shrink-0" />
                      </a>
                    ) : (
                      <span
                        className="inline-flex min-w-0 max-w-[280px] text-[12px] text-gold-tx"
                        title={s.id}
                      >
                        <UserText title={null}>{s.name || s.id}</UserText>
                      </span>
                    )}
                    <span className="inline-flex items-center gap-1">
                      <LinkTypeBadge linkType={s.linkType} />
                      {mod.sources.length > 1 && (
                        <button
                          type="button"
                          title="Split into a new mod"
                          aria-label="Split into a new mod"
                          onClick={() => splitSource(mod, s)}
                          className="flex h-5 w-5 items-center justify-center rounded-[4px] text-tx4 transition-colors hover:bg-hl hover:text-tx1"
                        >
                          <Split size={12} />
                        </button>
                      )}
                      <button
                        type="button"
                        title="Remove source"
                        aria-label="Remove source"
                        onClick={() => removeSource(mod, s)}
                        className="flex h-5 w-5 items-center justify-center rounded-[4px] text-tx4 transition-colors hover:bg-hl hover:text-danger"
                      >
                        <X size={12} />
                      </button>
                    </span>
                  </div>
                );
              })}
              {addSourceFor === mod.key ? (
                <div className="mt-1 flex items-center gap-1">
                  <select
                    value={addProvider.provider}
                    onChange={(e) =>
                      setAddProvider(
                        MOD_PROVIDERS.find((p) => p.provider === e.target.value) ??
                          MOD_PROVIDERS[0],
                      )
                    }
                    className="rounded-input border border-bd3 bg-sf px-1.5 py-1 text-[12px]"
                  >
                    {providerOptions(mod).map(({ def, disabledReason }) => (
                      <option key={def.provider} value={def.provider} disabled={!!disabledReason}>
                        {def.label}
                        {disabledReason ? ` (${disabledReason})` : ''}
                      </option>
                    ))}
                  </select>
                  <TextInput
                    className="w-40 py-1"
                    aria-label={`${addProvider.label} URL or id`}
                    placeholder={providerPlaceholder(addProvider, tenantId)}
                    value={addUrl}
                    onChange={(e) => setAddUrl(e.target.value)}
                  />
                  <Button
                    variant="primary"
                    onClick={() => {
                      const result = addProvider.parse(addUrl, tenantId);
                      if ('error' in result) toast.show(result.error, 'error');
                      else addSource(mod, addProvider, result.id);
                    }}
                  >
                    Add
                  </Button>
                  <Button variant="ghost" onClick={() => setAddSourceFor(null)}>
                    Cancel
                  </Button>
                </div>
              ) : providerOptions(mod).some((o) => !o.disabledReason) ? (
                <button
                  type="button"
                  onClick={() => {
                    setAddSourceFor(mod.key);
                    setAddProvider(providerOptions(mod).find((o) => !o.disabledReason)!.def);
                    setAddUrl('');
                  }}
                  className="mt-0.5 w-fit text-[12px] text-gold-tx"
                >
                  + Add source
                </button>
              ) : null}
            </div>
          );
        },
      },
      {
        id: 'modules',
        header: 'Module ids',
        cell: ({ row }) => (
          <div className="flex flex-col gap-1">
            {row.original.modules.map((m, i) => (
              <div key={i} className="flex flex-wrap items-center gap-1.5">
                <span className="font-mono text-[12px] text-tx1">{m.id}</span>
                <ProvenanceBadge provenance={m.prov} />
                {m.providers.map((p) => (
                  <ProviderBadge key={p} provider={p} />
                ))}
              </div>
            ))}
          </div>
        ),
      },
      {
        id: 'shared',
        header: 'Shared with',
        cell: ({ row }) =>
          row.original.sharedWith.length ? (
            <span className="text-[13px] text-tx2">{row.original.sharedWith.join(', ')}</span>
          ) : (
            <span className="text-[13px] text-tx4">—</span>
          ),
      },
      {
        accessorKey: 'reports',
        header: 'Reports (30 d)',
        cell: ({ getValue }) => <span className="font-mono">{getValue<number>()}</span>,
      },
      {
        id: 'actions',
        header: '',
        cell: ({ row }) => {
          const mod = row.original;
          if (unlinkConfirm === mod.key)
            return (
              <ConfirmPanel
                className="w-[280px] whitespace-normal"
                title={
                  <span className="flex min-w-0 items-baseline gap-1">
                    Unlink{' '}
                    <span className="flex min-w-0">
                      <UserText>{mod.name}</UserText>?
                    </span>
                  </span>
                }
                confirmLabel={unlinking ? 'Unlinking…' : 'Unlink'}
                busy={unlinking}
                onConfirm={() => unlink(mod)}
                onCancel={() => setUnlinkConfirm(null)}
              >
                <p>
                  It and its listings leave your mods; the catalog entry stays. Link it again to get
                  it back.
                </p>
              </ConfirmPanel>
            );
          return (
            <div className="flex items-center gap-1">
              <Button
                aria-label={`Crash reports for ${mod.name}`}
                title="Crash reports"
                className="w-8 justify-center px-0"
                onClick={() =>
                  navigate({
                    to: '/crash-reports',
                    search: { module: mod.modules[0]?.id },
                  })
                }
              >
                <Bug />
              </Button>
              <MergeMenu
                mod={mod}
                otherModsExist={pager.total > 1}
                onMerge={(targetModId) => merge(mod, targetModId)}
              />
              <Button
                variant="danger"
                aria-label={`Unlink ${mod.name}`}
                onClick={() => setUnlinkConfirm(mod.key)}
              >
                Unlink
              </Button>
            </div>
          );
        },
      },
    ],
    [
      addSourceFor,
      addProvider,
      addUrl,
      renamingMod,
      renameValue,
      addSource,
      merge,
      navigate,
      providerOptions,
      removeSource,
      saveRename,
      splitSource,
      toast,
      unlink,
      unlinkConfirm,
      unlinking,
      pager.total,
      tenantId,
    ],
  );

  return (
    <div className="pb-6">
      <PageHeader
        title="Mods"
        subtitle="Each mod is one entry linked to any number of listings — Nexus Mods, Steam Workshop, or GitHub. Module ids, sharing and crash reports attach to the mod, not the listing."
        actions={<RefreshButton onClick={() => query.refetch()} busy={query.isFetching} />}
      />
      <div className="px-6 py-2">
        <LinkModCard linked={linked} onLink={linkMod} onImportAll={importAll} />
      </div>
      <div className="mx-6 mt-2 overflow-hidden rounded-card border border-bd1 bg-sf">
        <div className="overflow-x-auto">
          <DataGrid
            columns={columns}
            data={mods}
            loading={query.isLoading}
            error={query.error}
            onRetry={() => void query.refetch()}
            empty="No linked mods yet."
          />
        </div>
        <div className="border-t border-bd2">
          <Pager
            page={Math.min(page, pager.pageCount)}
            pageCount={pager.pageCount}
            pageSize={pageSize}
            rangeLabel={`${pager.total === 0 ? 0 : (page - 1) * pageSize + 1}–${Math.min(page * pageSize, pager.total)} of ${pager.total.toLocaleString()}`}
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
