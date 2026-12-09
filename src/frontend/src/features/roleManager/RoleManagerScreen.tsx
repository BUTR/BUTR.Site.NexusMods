import { TriangleExclamationPoint } from 'lucide-react';
import { useMemo, useState, type ReactNode } from 'react';
import type { ColumnDef } from '@tanstack/react-table';
import type { DirectoryUserModel } from '@/api/generated/model/directoryUserModel';
import {
  useDirectorySearch,
  useRoleGrants,
  useGrantMutations,
  useSendTestEmail,
  grantKey,
  grantableRoles,
  canRevoke,
  integrationTypeScope,
  LOGIN_SCOPES,
  type GrantRow,
  type IdentityScope,
  type RoleName,
} from '@/features/roleManager/api';
import { apiErrorMessage } from '@/api/http';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Badge } from '@/components/app/Badge';
import { Button } from '@/components/app/Button';
import { RefreshButton } from '@/components/app/RefreshButton';
import { TextInput } from '@/components/app/TextInput';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { DataGrid } from '@/components/app/DataGrid';
import { ConfirmPanel } from '@/components/app/ConfirmPanel';
import { UserText } from '@/components/app/UserText';
import { useToast } from '@/components/app/toast';
import { useDebounced } from '@/lib/useDebounced';
import { useAuth } from '@/lib/auth/AuthContext';
import { cn } from '@/lib/cn';

const SCOPES: { value: IdentityScope; label: string }[] = [
  { value: 'site', label: 'All / site' },
  { value: 'nexusmods', label: 'Nexus Mods' },
  { value: 'steam', label: 'Steam' },
  { value: 'github', label: 'GitHub' },
  { value: 'discord', label: 'Discord' },
  { value: 'gog', label: 'GOG' },
];

// 'site' is always available; the others require the selected user to have that identity.
const ATTACH_META: Record<IdentityScope, { token: string; label: string }> = {
  site: { token: 'site', label: 'Site account' },
  nexusmods: { token: 'nexusmods', label: 'Nexus Mods' },
  steam: { token: 'steam', label: 'Steam' },
  github: { token: 'github', label: 'GitHub' },
  discord: { token: 'discord', label: 'Discord' },
  gog: { token: 'gog', label: 'GOG' },
};

const ROLE_TOKEN: Record<RoleName, string> = {
  Administrator: 'delete',
  Moderator: 'byapi',
};

const SCOPE_PLACEHOLDER: Record<IdentityScope, string> = {
  site: 'Search any handle, external id or site user id…',
  nexusmods: 'Search Nexus Mods name or id…',
  steam: 'Search Steam name or id…',
  github: 'Search GitHub name or id…',
  discord: 'Search Discord id…',
  gog: 'Search GOG id…',
};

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
      aria-pressed={active}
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

// Wire casing of IntegrationType varies; the scope key normalises it before the label lookup.
const identityLabel = (type: string): string => {
  const scope = integrationTypeScope(type);
  return scope === 'site' ? type : ATTACH_META[scope].label;
};

const hasIdentity = (u: DirectoryUserModel, scope: IdentityScope): boolean =>
  scope === 'site' || u.identities.some((i) => i.type.toLowerCase() === scope);

export function RoleManagerScreen() {
  const toast = useToast();
  const { role: callerRole } = useAuth();
  const allowedRoles = useMemo(() => grantableRoles(callerRole), [callerRole]);

  const [scope, setScope] = useState<IdentityScope>('site');
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<DirectoryUserModel | null>(null);
  const [role, setRole] = useState<RoleName>('Moderator');
  const [attach, setAttach] = useState<IdentityScope>('nexusmods');

  const debouncedSearch = useDebounced(search);
  const { users: results, query: searchQuery } = useDirectorySearch(scope, debouncedSearch);
  const searchSettling = search.trim() !== debouncedSearch.trim() || searchQuery.isFetching;
  const { rows: grants, query: grantsQuery } = useRoleGrants();
  const mutations = useGrantMutations();
  const pending = mutations.pending;
  const [revokeConfirm, setRevokeConfirm] = useState<string | null>(null);

  const { sendTestEmail, sending: sendingTest } = useSendTestEmail();
  const [testEmail, setTestEmail] = useState('');

  const sendTest = () => {
    const to = testEmail.trim();
    if (!to) return;
    sendTestEmail(
      to,
      () => toast.show(`Test email sent to ${to}.`, 'success'),
      (e) => toast.show(apiErrorMessage(e, 'Could not send the test email.'), 'error'),
    );
  };

  const selectUser = (u: DirectoryUserModel) => {
    setSelected(u);
    setRole(allowedRoles[0] ?? 'Moderator');
    setAttach(LOGIN_SCOPES.find((s) => hasIdentity(u, s)) ?? 'nexusmods');
  };

  const loginIdentities = selected ? LOGIN_SCOPES.filter((s) => hasIdentity(selected, s)) : [];
  const canGrant = loginIdentities.includes(attach) && allowedRoles.includes(role);

  const grant = () => {
    if (!selected || !canGrant || pending) return;
    mutations.addGrant(selected.userId, role, attach, () =>
      toast.show(`${role} granted to ${selected.name} (${ATTACH_META[attach].label}).`, 'success'),
    );
  };

  const revoke = (row: GrantRow) => {
    if (pending) return;
    mutations.removeGrant(row, () => {
      setRevokeConfirm(null);
      toast.show(`Revoked ${row.role} from ${row.user}.`, 'success');
    });
  };

  const grantColumns = useMemo<ColumnDef<GrantRow, unknown>[]>(
    () => [
      {
        accessorKey: 'user',
        header: 'User',
        cell: ({ getValue }) => (
          <span className="flex min-w-0 max-w-[240px]">
            <UserText className="text-[13px] font-medium text-tx1">{getValue<string>()}</UserText>
          </span>
        ),
      },
      {
        accessorKey: 'role',
        header: 'Role',
        cell: ({ getValue }) => {
          const r = getValue<RoleName>();
          return <Badge tokenKey={ROLE_TOKEN[r]}>{r === 'Administrator' ? 'Admin' : 'Mod'}</Badge>;
        },
      },
      {
        id: 'attach',
        header: 'Attached to',
        cell: ({ row }) => {
          const a = row.original.attach;
          return (
            <span className="inline-flex items-center gap-1.5">
              <Badge tokenKey={ATTACH_META[a].token}>{ATTACH_META[a].label}</Badge>
              {a !== 'site' && (
                <span className="inline-flex items-center gap-1 text-[12px] text-warn">
                  <TriangleExclamationPoint size={12} />
                  Follows account
                </span>
              )}
            </span>
          );
        },
      },
      {
        id: 'granted',
        header: 'Granted',
        cell: ({ row }) => (
          <span className="text-[13px] text-tx3">
            <span className="font-mono">{row.original.date}</span> · {row.original.by}
          </span>
        ),
      },
      {
        id: 'revoke',
        header: '',
        cell: ({ row }) =>
          !canRevoke(callerRole, row.original, grants) ? null : revokeConfirm ===
            grantKey(row.original) ? (
            <ConfirmPanel
              className="w-[280px] whitespace-normal"
              title={
                <span className="flex min-w-0 items-baseline gap-1">
                  Revoke {row.original.role} from{' '}
                  <span className="flex min-w-0">
                    <UserText>{row.original.user}</UserText>?
                  </span>
                </span>
              }
              confirmLabel={pending ? 'Revoking…' : 'Revoke'}
              busy={pending}
              onConfirm={() => revoke(row.original)}
              onCancel={() => setRevokeConfirm(null)}
            >
              <p>They lose {row.original.role} access on this game.</p>
            </ConfirmPanel>
          ) : (
            <Button
              variant="danger"
              disabled={pending}
              aria-label={`Revoke ${row.original.role} from ${row.original.user}`}
              onClick={() => setRevokeConfirm(grantKey(row.original))}
            >
              Revoke
            </Button>
          ),
      },
    ],
    // `revoke` closes over `mutations`, which is rebuilt each render; `pending` tracks its state.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [revokeConfirm, pending, callerRole, grants],
  );

  return (
    <div className="pb-6">
      <PageHeader
        title="Role Manager"
        subtitle={
          <span className="inline-flex items-center gap-2">
            Grant and revoke staff roles
            <Badge tokenKey="failed">Administrator only</Badge>
          </span>
        }
      />

      <div className="space-y-3 px-6 py-2">
        <Card>
          <CardHeader>
            <CardTitle>Find user</CardTitle>
          </CardHeader>
          <CardBody className="space-y-3">
            <div className="flex flex-wrap items-center gap-2">
              <SegmentedControl
                segments={SCOPES}
                value={scope}
                onChange={(v) => {
                  setScope(v);
                  setSearch('');
                }}
              />
              <TextInput
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder={SCOPE_PLACEHOLDER[scope]}
                aria-label="Search users"
                className="w-72"
              />
            </div>

            <div className="divide-y divide-bd2 overflow-hidden rounded-input border border-bd1">
              {search.trim().length < 2 ? (
                <div className="px-3 py-6 text-center text-[13px] text-tx3">
                  Type at least two characters to search.
                </div>
              ) : searchQuery.isError ? (
                <div role="alert" className="px-3 py-6 text-center text-[13px] text-danger">
                  {apiErrorMessage(searchQuery.error, 'Could not search users.')}
                </div>
              ) : results.length === 0 ? (
                <div className="px-3 py-6 text-center text-[13px] text-tx3">
                  {searchSettling ? 'Searching…' : 'No users match this scope.'}
                </div>
              ) : (
                results.map((u) => {
                  const isActive = selected?.userId === u.userId;
                  const identities = u.identities
                    .map((i) => `${identityLabel(i.type)}: ${i.name ?? i.externalId}`)
                    .join(' · ');
                  return (
                    <button
                      key={u.userId}
                      type="button"
                      aria-pressed={isActive}
                      onClick={() => selectUser(u)}
                      className={cn(
                        'flex w-full min-w-0 items-center justify-between gap-3 px-3 py-2 text-left transition-colors hover:bg-hl',
                        isActive && 'bg-goldbg',
                      )}
                    >
                      <UserText className="text-[13px] font-medium text-tx1">{u.name}</UserText>
                      <UserText className="text-[12px] text-tx3">
                        {identities || 'Site account'}
                      </UserText>
                    </button>
                  );
                })
              )}
            </div>
          </CardBody>
        </Card>

        {selected && (
          <Card>
            <CardHeader>
              <CardTitle>
                <span className="flex min-w-0 items-baseline gap-1">
                  Grant role to <UserText>{selected.name}</UserText>
                </span>
              </CardTitle>
            </CardHeader>
            <CardBody className="space-y-4">
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-[12px] font-medium text-tx3">Role:</span>
                {allowedRoles.length > 1 ? (
                  <SegmentedControl
                    segments={allowedRoles.map((r) => ({ value: r, label: r }))}
                    value={role}
                    onChange={setRole}
                  />
                ) : (
                  <span className="text-[13px] text-tx1">{allowedRoles[0] ?? 'None'}</span>
                )}
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <span className="text-[12px] font-medium text-tx3">Sign-in identity:</span>
                {LOGIN_SCOPES.map((s) => (
                  <Chip
                    key={s}
                    active={attach === s}
                    disabled={!hasIdentity(selected, s)}
                    onClick={() => setAttach(s)}
                  >
                    {ATTACH_META[s].label}
                  </Chip>
                ))}
              </div>

              {loginIdentities.length === 0 ? (
                <div className="flex gap-2 rounded-input border border-goldbd1 bg-(--b-pending-bg) px-3 py-2 text-[13px] text-(--b-pending-fg)">
                  <TriangleExclamationPoint size={14} className="mt-0.5" />
                  This user has no Nexus Mods or Steam sign-in identity, so there is nothing to
                  attach a role to.
                </div>
              ) : (
                <div className="rounded-input border border-bd2 bg-sf px-3 py-2 text-[13px] text-tx3">
                  The role is attached to the {ATTACH_META[attach].label} sign-in identity. It
                  follows that identity if the account is later split or merged, and is removed only
                  if the identity is deleted.
                </div>
              )}

              <Button variant="primary" disabled={!canGrant || pending} onClick={grant}>
                {pending ? 'Saving…' : 'Grant'}
              </Button>
            </CardBody>
          </Card>
        )}

        <Card>
          <CardHeader
            actions={
              <RefreshButton onClick={() => grantsQuery.refetch()} busy={grantsQuery.isFetching} />
            }
          >
            <CardTitle>Active role grants</CardTitle>
          </CardHeader>
          <DataGrid
            columns={grantColumns}
            data={grants}
            loading={grantsQuery.isLoading}
            error={grantsQuery.error}
            onRetry={() => void grantsQuery.refetch()}
            empty="No active grants."
          />
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Email diagnostics</CardTitle>
          </CardHeader>
          <CardBody className="space-y-3">
            <p className="text-[13px] text-tx3">
              Send a plain test email to verify the SMTP configuration.
            </p>
            <div className="flex flex-wrap items-center gap-2">
              <TextInput
                type="email"
                value={testEmail}
                onChange={(e) => setTestEmail(e.target.value)}
                placeholder="you@example.com"
                className="w-72"
              />
              <Button
                variant="primary"
                disabled={sendingTest || !testEmail.trim()}
                onClick={sendTest}
              >
                {sendingTest ? 'Sending…' : 'Send test email'}
              </Button>
            </div>
          </CardBody>
        </Card>
      </div>
    </div>
  );
}
