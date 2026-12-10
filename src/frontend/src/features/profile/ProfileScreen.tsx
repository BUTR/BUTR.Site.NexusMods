import { RefreshCw, TriangleExclamationPoint } from 'lucide-react';
import { useState } from 'react';
import { useAuth } from '@/lib/auth/AuthContext';
import { publicUrl } from '@/lib/publicUrl';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Button } from '@/components/app/Button';
import { ProviderBadge } from '@/components/app/Badge';
import { providerLabel } from '@/components/app/badgeTokens';
import { useToast } from '@/components/app/toast';
import {
  appUserUpdateProfile,
  appUserResendEmailConfirmation,
} from '@/api/generated/app-user/app-user';
import { apiErrorMessage } from '@/api/http';
import {
  startProviderLink,
  removeProviderLink,
  detachProvider,
  fetchDetachPreview,
  fetchRemovePreview,
  useLinkedIntegrations,
  useInvalidateIntegrations,
  type LinkableProvider,
  type RedirectProvider,
} from '@/features/integrations/api';
import type { IntegrationDetachPreviewModel } from '@/api/generated/model/integrationDetachPreviewModel';
import type { IntegrationRemovePreviewModel } from '@/api/generated/model/integrationRemovePreviewModel';
import { tenantName } from '@/lib/tenant';
import { GogLinkPanel } from '@/features/integrations/GogLinkPanel';

type ProviderId = 'NexusMods' | 'GitHub' | 'Discord' | 'Steam' | 'GOG';

interface ProviderRowDef {
  id: ProviderId;
  usedFor: string;
}

const PROVIDER_ROWS: ProviderRowDef[] = [
  {
    id: 'NexusMods',
    usedFor: 'Sign-in and account identity, and linking Nexus Mods mods you own.',
  },
  {
    id: 'GitHub',
    usedFor:
      'Linking mods hosted on GitHub, and auto-resolving crash report groups from merged pull requests that reference them.',
  },
  { id: 'Discord', usedFor: 'Community role sync and notifications.' },
  {
    id: 'Steam',
    usedFor:
      'Sign-in and account identity, linking Steam Workshop items you own, and confirming game ownership.',
  },
  { id: 'GOG', usedFor: 'Confirming GOG game ownership.' },
];

const DEFAULT_AVATAR = publicUrl('providers/default_profile.webp');

export function ProfileScreen() {
  const { profile, role, status, isDemo, refreshProfile } = useAuth();
  const toast = useToast();
  const invalidateIntegrations = useInvalidateIntegrations();

  const [username, setUsername] = useState(profile?.name ?? '');
  const [email, setEmail] = useState(profile?.email ?? '');
  const [savingDetails, setSavingDetails] = useState(false);
  const [resending, setResending] = useState(false);

  const detailsDirty =
    username.trim() !== (profile?.name ?? '') || email.trim() !== (profile?.email ?? '');

  // The JWT bakes integration state at login and never refreshes it, so linked state is read from
  // the API; demo mode uses a local toggle instead.
  const { byType } = useLinkedIntegrations(status === 'authenticated' && !isDemo);
  const [demoLinked, setDemoLinked] = useState<Record<ProviderId, boolean>>(() => ({
    NexusMods: !!profile?.nexusModsUserId,
    GitHub: !!profile?.gitHubUserId,
    Discord: !!profile?.discordUserId,
    Steam: !!profile?.steamUserId,
    GOG: !!profile?.gogUserId,
  }));
  const [expanded, setExpanded] = useState<ProviderId | null>(null);
  const [busy, setBusy] = useState(false);
  // Detach is one-way, so it confirms first, listing the mod sources that will be split out.
  const [detachConfirm, setDetachConfirm] = useState<{
    id: ProviderId;
    loading: boolean;
    affected: IntegrationDetachPreviewModel[];
  } | null>(null);
  // Disconnect also confirms first: it removes the mods from "your mods" (catalog kept) and deletes
  // the roles on this identity.
  const [disconnectConfirm, setDisconnectConfirm] = useState<{
    id: ProviderId;
    loading: boolean;
    preview: IntegrationRemovePreviewModel | null;
  } | null>(null);
  // GOG's redirect never returns to this app, so link/reconnect opens an inline paste-URL panel.
  const [gogPanelOpen, setGogPanelOpen] = useState(false);

  const isLinked = (id: ProviderId): boolean => (isDemo ? demoLinked[id] : byType.has(id));

  const linkedCount = PROVIDER_ROWS.filter((r) => isLinked(r.id)).length;

  // invalidatedAt is set when the health sweep finds the credential dead; prompt a reconnect.
  const needsReauth = (id: ProviderId): boolean => !isDemo && byType.get(id)?.invalidatedAt != null;

  // Only NexusMods/Steam can sign in; an account must keep one, so the last is not detachable.
  const isLoginCapable = (id: ProviderId): boolean => id === 'NexusMods' || id === 'Steam';
  const loginCapableLinkedCount = PROVIDER_ROWS.filter(
    (r) => isLinked(r.id) && isLoginCapable(r.id),
  ).length;
  const canDetach = (id: ProviderId): boolean => !isLoginCapable(id) || loginCapableLinkedCount > 1;
  // The last login-capable identity cannot be disconnected either.
  const canDisconnect = (id: ProviderId): boolean =>
    !isLoginCapable(id) || loginCapableLinkedCount > 1;

  // "Primary" is the signed-in identity (profile.providerType); detaching or disconnecting it would
  // orphan the session. Compared case-insensitively: the API emits camelCase ("steam") while
  // ProviderId is PascalCase.
  const isPrimaryProvider = (id: ProviderId): boolean =>
    profile?.providerType != null && profile.providerType.toLowerCase() === id.toLowerCase();
  // The Nexus Mods identity is established at sign-in, so it cannot be linked or reconnected here.
  const canLinkHere = (id: ProviderId): boolean => id !== 'NexusMods';

  const currentValue = (id: ProviderId): string => {
    if (id === 'NexusMods') return profile?.name ?? byType.get(id)?.name ?? 'Nexus Mods user';
    if (isDemo) return `${id.toLowerCase()}-user`;
    return byType.get(id)?.name ?? byType.get(id)?.externalId ?? '';
  };

  const currentUrl = (id: ProviderId): string | null =>
    isDemo ? null : (byType.get(id)?.profileUrl ?? null);

  const failToast = (e: unknown) =>
    toast.show(apiErrorMessage(e, 'Something went wrong.'), 'error');

  const saveDetails = async () => {
    if (isDemo) {
      toast.show('Editing your profile is unavailable in demo mode.', 'info');
      return;
    }
    const nextUsername = username.trim();
    const nextEmail = email.trim();
    const emailChanged = nextEmail !== (profile?.email ?? '');
    setSavingDetails(true);
    try {
      await appUserUpdateProfile({
        username: nextUsername || undefined,
        email: nextEmail || undefined,
      });
      await refreshProfile();
      toast.show(
        emailChanged && nextEmail
          ? 'Saved. Check your inbox to confirm your new email.'
          : 'Profile saved.',
        'info',
      );
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not save your profile.'), 'error');
    } finally {
      setSavingDetails(false);
    }
  };

  const resendConfirmation = async () => {
    setResending(true);
    try {
      await appUserResendEmailConfirmation();
      toast.show('Confirmation email sent. Check your inbox.', 'info');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not send the confirmation email.'), 'error');
    } finally {
      setResending(false);
    }
  };

  // Opens provider auth in a new tab; IntegrationCallbackScreen finishes it and handles conflicts.
  const link = (id: ProviderId) => {
    if (!canLinkHere(id)) return;
    if (isDemo) {
      setDemoLinked((prev) => ({ ...prev, [id]: true }));
      toast.show(`Linked ${providerLabel(id)} (demo)`, 'info');
      return;
    }
    if (id === 'GOG') {
      setExpanded(null);
      setGogPanelOpen(true);
      return;
    }
    setBusy(true);
    startProviderLink(id as RedirectProvider)
      .catch(failToast)
      .finally(() => setBusy(false));
  };

  const requestDisconnect = (id: ProviderId) => {
    if (isPrimaryProvider(id)) return;
    if (isDemo) {
      setDemoLinked((prev) => ({ ...prev, [id]: false }));
      setExpanded(null);
      toast.show(`Disconnected ${providerLabel(id)} (demo)`, 'info');
      return;
    }
    setDisconnectConfirm({ id, loading: true, preview: null });
    fetchRemovePreview(id as LinkableProvider)
      .then((preview) => setDisconnectConfirm({ id, loading: false, preview }))
      .catch((e) => {
        setDisconnectConfirm(null);
        failToast(e);
      });
  };

  const disconnect = (id: ProviderId) => {
    if (isPrimaryProvider(id) || isDemo) return;
    setBusy(true);
    removeProviderLink(id as LinkableProvider)
      .then(() => {
        invalidateIntegrations();
        setDisconnectConfirm(null);
        setExpanded(null);
        toast.show(`${providerLabel(id)} disconnected.`, 'info');
      })
      .catch(failToast)
      .finally(() => setBusy(false));
  };

  const requestDetach = (id: ProviderId) => {
    if (isPrimaryProvider(id) || isDemo) return;
    setDetachConfirm({ id, loading: true, affected: [] });
    fetchDetachPreview(id as LinkableProvider)
      .then((affected) => setDetachConfirm({ id, loading: false, affected }))
      .catch((e) => {
        setDetachConfirm(null);
        failToast(e);
      });
  };

  const detach = (id: ProviderId) => {
    if (isPrimaryProvider(id) || isDemo) return;
    setBusy(true);
    detachProvider(id as LinkableProvider)
      .then(() => {
        invalidateIntegrations();
        setDetachConfirm(null);
        setExpanded(null);
        toast.show(
          `${providerLabel(id)} detached into its own account — sign in with it to use it.`,
          'info',
        );
      })
      .catch(failToast)
      .finally(() => setBusy(false));
  };

  return (
    <div className="pb-6">
      <PageHeader title="Profile" subtitle="Your account and linked providers" />

      <div className="flex flex-wrap items-start gap-4 px-6 py-2">
        <Card className="w-[280px] shrink-0">
          <CardBody className="flex flex-col items-center text-center">
            <img
              src={profile?.avatarUrl || DEFAULT_AVATAR}
              alt=""
              className="h-20 w-20 rounded-full border border-bd1 object-cover"
            />
            <div className="mt-3 text-[16px] font-semibold text-tx1">
              {profile?.name ?? 'Anonymous'}
            </div>
            <div className="mt-1 text-[12px] text-tx3">{role}</div>
          </CardBody>
        </Card>

        <Card className="min-w-[320px] flex-1">
          <CardHeader>
            <CardTitle>Account details</CardTitle>
          </CardHeader>
          <CardBody className="flex flex-col gap-4">
            <div className="flex flex-col gap-1.5">
              <label className="text-[12px] text-tx3" htmlFor="profile-username">
                Display name
              </label>
              <input
                id="profile-username"
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                disabled={isDemo || savingDetails}
                className="rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1 disabled:opacity-60"
                placeholder="Your display name"
              />
            </div>

            <div className="flex flex-col gap-1.5">
              <div className="flex items-center gap-2">
                <label className="text-[12px] text-tx3" htmlFor="profile-email">
                  Email
                </label>
                {profile?.email &&
                  (profile.emailConfirmed ? (
                    <span className="rounded-full bg-ok-bg px-2 py-0.5 text-[11px] font-medium text-ok">
                      Verified
                    </span>
                  ) : (
                    <span className="rounded-full bg-warn-bg px-2 py-0.5 text-[11px] font-medium text-warn">
                      Unverified
                    </span>
                  ))}
              </div>
              <input
                id="profile-email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                disabled={isDemo || savingDetails}
                className="rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1 disabled:opacity-60"
                placeholder="you@example.com"
              />
              <p className="text-[12px] text-tx4">
                Used for account alerts. Changing it requires re-confirmation.
              </p>
              {profile?.email && !profile.emailConfirmed && (
                <button
                  type="button"
                  onClick={resendConfirmation}
                  disabled={resending}
                  className="self-start text-[12px] text-gold-tx hover:underline disabled:opacity-60"
                >
                  {resending ? 'Sending…' : 'Resend confirmation email'}
                </button>
              )}
            </div>

            <div>
              <Button
                variant="primary"
                onClick={saveDetails}
                disabled={isDemo || savingDetails || !detailsDirty}
              >
                {savingDetails ? 'Saving…' : 'Save changes'}
              </Button>
            </div>
          </CardBody>
        </Card>

        <Card className="min-w-[320px] flex-1">
          <CardHeader>
            <CardTitle>Linked accounts</CardTitle>
          </CardHeader>
          <CardBody className="p-0">
            {PROVIDER_ROWS.map((row) => {
              const linked = isLinked(row.id);
              const isPrimary = isPrimaryProvider(row.id);
              const isOpen = expanded === row.id;
              const url = linked ? currentUrl(row.id) : null;
              return (
                <div key={row.id} className="border-b border-bd2 last:border-0">
                  <div className="flex items-center gap-3 px-4 py-3">
                    <ProviderBadge provider={row.id} />
                    <div className="min-w-0 flex-1">
                      {linked && url ? (
                        <a
                          href={url}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="text-[13px] text-tx2 hover:underline"
                        >
                          {currentValue(row.id)}
                        </a>
                      ) : (
                        <span className={linked ? 'text-[13px] text-tx2' : 'text-[13px] text-tx4'}>
                          {linked ? currentValue(row.id) : 'Not linked'}
                        </span>
                      )}
                      {!linked && (
                        <div className="mt-0.5 text-[12px] text-tx4">Used for: {row.usedFor}</div>
                      )}
                      {linked && needsReauth(row.id) && (
                        <div className="mt-0.5 text-[12px] font-medium text-amber-600 dark:text-amber-500">
                          Needs re-authentication — reconnect below
                        </div>
                      )}
                    </div>
                    <div className="flex shrink-0 items-center gap-2">
                      {linked ? (
                        <Button onClick={() => setExpanded((c) => (c === row.id ? null : row.id))}>
                          Manage
                        </Button>
                      ) : (
                        <Button
                          variant="primary"
                          disabled={busy || isPrimary || !canLinkHere(row.id)}
                          onClick={() => link(row.id)}
                          title={
                            !canLinkHere(row.id)
                              ? 'Nexus Mods is connected by signing in with it.'
                              : undefined
                          }
                        >
                          Link
                        </Button>
                      )}
                    </div>
                  </div>

                  {linked && isOpen && (
                    <div className="border-t border-bd2 bg-bg px-4 py-3">
                      <div className="text-[12px] text-tx3">Used for: {row.usedFor}</div>
                      <div className="mt-3 flex flex-wrap items-center gap-2">
                        {isPrimary ? (
                          <span className="text-[12px] text-tx4">
                            You're signed in with this account — it can't be disconnected or
                            detached in this session.
                          </span>
                        ) : (
                          <>
                            {canLinkHere(row.id) && (
                              <Button
                                variant={needsReauth(row.id) ? 'primary' : undefined}
                                disabled={busy}
                                onClick={() => link(row.id)}
                              >
                                <RefreshCw size={14} />
                                Reconnect
                              </Button>
                            )}
                            <Button
                              variant="danger"
                              disabled={
                                busy || !canDisconnect(row.id) || disconnectConfirm?.id === row.id
                              }
                              onClick={() => requestDisconnect(row.id)}
                              title={
                                canDisconnect(row.id)
                                  ? 'Remove this identity from your account (mods stay in the catalog; roles are lost)'
                                  : 'This is your only sign-in method — link another before disconnecting.'
                              }
                            >
                              Disconnect
                            </Button>
                            {!isDemo && linkedCount > 1 && canDetach(row.id) && (
                              <Button
                                disabled={busy || detachConfirm?.id === row.id}
                                onClick={() => requestDetach(row.id)}
                                title="Move this identity (and the mods it owns) into a separate account"
                              >
                                Detach into own account
                              </Button>
                            )}
                          </>
                        )}
                      </div>

                      {detachConfirm?.id === row.id && (
                        <div className="mt-3 space-y-2 rounded-input border border-goldbd1 bg-(--b-pending-bg) px-3 py-2.5 text-[13px] text-(--b-pending-fg)">
                          <div className="flex items-center gap-1.5 font-medium">
                            <TriangleExclamationPoint size={14} />
                            Detaching {providerLabel(row.id)} is permanent and cannot be undone.
                          </div>
                          <p>
                            {providerLabel(row.id)} and the mods it owns move into a separate
                            account you can sign in to with it. Reconnecting later does not merge
                            them back automatically.
                          </p>
                          {detachConfirm.loading ? (
                            <p className="text-tx3">Checking which mods are affected…</p>
                          ) : detachConfirm.affected.length > 0 ? (
                            <div>
                              <p>
                                These listings will be split out of your shared mods into their own
                                mods:
                              </p>
                              <ul className="mt-1 list-disc space-y-0.5 pl-5">
                                {detachConfirm.affected.map((a) => (
                                  <li key={`${a.provider}:${a.providerModId}`}>
                                    <span className="font-medium">
                                      {a.listingName || a.providerModId}
                                    </span>
                                    {a.modName ? (
                                      <span className="text-tx3"> — from “{a.modName}”</span>
                                    ) : null}
                                  </li>
                                ))}
                              </ul>
                            </div>
                          ) : (
                            <p>No shared mods are affected.</p>
                          )}
                          <div className="flex flex-wrap items-center gap-2 pt-1">
                            <Button
                              variant="danger"
                              disabled={busy || detachConfirm.loading}
                              onClick={() => detach(row.id)}
                            >
                              Detach permanently
                            </Button>
                            <Button disabled={busy} onClick={() => setDetachConfirm(null)}>
                              Cancel
                            </Button>
                          </div>
                        </div>
                      )}

                      {disconnectConfirm?.id === row.id && (
                        <div className="mt-3 space-y-2 rounded-input border border-goldbd1 bg-(--b-pending-bg) px-3 py-2.5 text-[13px] text-(--b-pending-fg)">
                          <div className="font-medium">Disconnect {providerLabel(row.id)}?</div>
                          <p>
                            {providerLabel(row.id)} is removed from your account. Unlike detaching,
                            this does not move anything into a separate account: the mods below
                            leave your mods (their catalog entries and data stay), and any roles
                            granted through {providerLabel(row.id)} are permanently lost —
                            reconnecting later won’t restore them.
                          </p>
                          {disconnectConfirm.loading ? (
                            <p className="text-tx3">Checking what will be removed…</p>
                          ) : (
                            <>
                              {disconnectConfirm.preview &&
                                disconnectConfirm.preview.listings.length > 0 && (
                                  <div>
                                    <p>These mods will leave your mods (kept in the catalog):</p>
                                    <ul className="mt-1 list-disc space-y-0.5 pl-5">
                                      {disconnectConfirm.preview.listings.map((a) => (
                                        <li key={`${a.provider}:${a.providerModId}`}>
                                          <span className="font-medium">
                                            {a.listingName || a.providerModId}
                                          </span>
                                          {a.modName ? (
                                            <span className="text-tx3"> — from “{a.modName}”</span>
                                          ) : null}
                                        </li>
                                      ))}
                                    </ul>
                                  </div>
                                )}
                              {disconnectConfirm.preview &&
                                disconnectConfirm.preview.roles.length > 0 && (
                                  <div>
                                    <p className="font-medium">
                                      These roles will be permanently lost:
                                    </p>
                                    <ul className="mt-1 list-disc space-y-0.5 pl-5">
                                      {disconnectConfirm.preview.roles.map((r) => (
                                        <li key={`${r.tenant}:${r.role}`}>
                                          <span className="font-medium">{r.role}</span>
                                          <span className="text-tx3">
                                            {' '}
                                            — {tenantName(Number(r.tenant))}
                                          </span>
                                        </li>
                                      ))}
                                    </ul>
                                  </div>
                                )}
                              {disconnectConfirm.preview &&
                                disconnectConfirm.preview.listings.length === 0 &&
                                disconnectConfirm.preview.roles.length === 0 && (
                                  <p>Nothing else is affected.</p>
                                )}
                            </>
                          )}
                          <div className="flex flex-wrap items-center gap-2 pt-1">
                            <Button
                              variant="danger"
                              disabled={busy || disconnectConfirm.loading}
                              onClick={() => disconnect(row.id)}
                            >
                              Disconnect
                            </Button>
                            <Button disabled={busy} onClick={() => setDisconnectConfirm(null)}>
                              Cancel
                            </Button>
                          </div>
                        </div>
                      )}

                      {!canDisconnect(row.id) && (
                        <p className="mt-2 text-[12px] text-tx4">
                          This is your only sign-in method. Link another sign-in account before
                          disconnecting {providerLabel(row.id)}.
                        </p>
                      )}
                    </div>
                  )}

                  {row.id === 'GOG' && gogPanelOpen && !isDemo && (
                    <GogLinkPanel
                      onLinked={() => {
                        setGogPanelOpen(false);
                        invalidateIntegrations();
                        toast.show('GOG account linked.', 'info');
                      }}
                      onCancel={() => setGogPanelOpen(false)}
                    />
                  )}
                </div>
              );
            })}
          </CardBody>
        </Card>
      </div>
    </div>
  );
}
