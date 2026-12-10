import { useEffect, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Button } from '@/components/app/Button';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { useToast } from '@/components/app/toast';
import { useAuth } from '@/lib/auth/AuthContext';
import {
  notificationsGetPreferences,
  notificationsUpdatePreferences,
} from '@/api/generated/notifications/notifications';
import type { NotificationPreferencesModel } from '@/api/generated/model/notificationPreferencesModel';
import type { NotificationPreferenceItemModel } from '@/api/generated/model/notificationPreferenceItemModel';
import { unwrap, apiErrorMessage } from '@/api/http';

// Keyed by the backend's PascalCase NotificationType/DiscordNotificationMode names; must stay in
// sync with Domain/Enums/NotificationType.cs.
const TYPE_LABELS: Record<string, { title: string; description: string }> = {
  NewCrashReportFingerprint: {
    title: 'New unique crash',
    description: 'A crash with a signature never seen before, involving a mod you maintain.',
  },
  NewCrashReport: {
    title: 'Any new crash',
    description:
      'Every crash report involving your mods (may repeat a known issue — can be noisy).',
  },
  IntegrationLinked: {
    title: 'Account linked',
    description: 'A provider account was linked to your BUTR account.',
  },
  IntegrationUnlinked: {
    title: 'Account unlinked',
    description: 'A provider account was disconnected or detached from your BUTR account.',
  },
  RoleGranted: {
    title: 'Role granted',
    description: 'You were granted a staff role on a community.',
  },
  ModuleIdDistributedByAnotherAuthor: {
    title: 'Module distributed by another author',
    description:
      'Another author uploaded a Nexus Mods mod or Steam Workshop item that distributes a module id you use.',
  },
  IntegrationNeedsReauth: {
    title: 'Connection needs re-authentication',
    description: 'A linked provider account stopped working and needs to be reconnected.',
  },
  WebhookDisabled: {
    title: 'Webhook disabled',
    description: 'One of your webhooks kept failing and was turned off automatically.',
  },
};

const DISCORD_DM = 'DirectMessage';
const DISCORD_WEBHOOK = 'Webhook';

// Fallback label for a type missing from TYPE_LABELS.
const humanize = (name: string) => name.replace(/([a-z])([A-Z])/g, '$1 $2');

const PREFERENCES_KEY = ['/api/v1/user/notifications/preferences'] as const;

export function NotificationsCard() {
  const toast = useToast();
  const { status } = useAuth();
  const queryClient = useQueryClient();
  // Demo mode is included; the demo resolver seeds and persists these endpoints for the session.
  const enabled = status === 'authenticated';

  const query = useQuery({
    queryKey: PREFERENCES_KEY,
    queryFn: () => notificationsGetPreferences(),
    enabled,
  });

  const server = query.data ? unwrap<NotificationPreferencesModel | null>(query.data) : null;

  const [draft, setDraft] = useState<NotificationPreferencesModel | null>(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- re-seeds the draft whenever server data refetches
    if (server) setDraft(server);
  }, [server]);

  if (!enabled) {
    return (
      <Card className="max-w-[560px]">
        <CardHeader>
          <CardTitle>Notifications</CardTitle>
        </CardHeader>
        <CardBody>
          <p className="text-[13px] text-tx3">
            Sign in to manage where your notifications are delivered.
          </p>
        </CardBody>
      </Card>
    );
  }

  const emailDisabled = !server?.emailAvailable;
  const discordUnavailable =
    draft?.discordMode === DISCORD_WEBHOOK ? !draft?.discordWebhookUrl : !server?.discordLinked;

  // Direct messages without a linked Discord account cannot deliver, so switching to them drops the
  // Discord ticks. Webhook mode keeps them while its URL is being entered.
  const setDiscordMode = (mode: string) =>
    setDraft((d) => {
      if (!d) return d;
      const unavailable = mode === DISCORD_DM && !server?.discordLinked;
      return {
        ...d,
        discordMode: mode as NotificationPreferencesModel['discordMode'],
        preferences: unavailable
          ? d.preferences.map((p) => ({ ...p, discord: false }))
          : d.preferences,
      };
    });

  const setChannel = (type: string, channel: 'email' | 'discord', value: boolean) =>
    setDraft((d) =>
      d
        ? {
            ...d,
            preferences: d.preferences.map((p) =>
              p.type === type ? { ...p, [channel]: value } : p,
            ),
          }
        : d,
    );

  const save = async () => {
    if (!draft) return;
    setSaving(true);
    try {
      await notificationsUpdatePreferences({
        preferences: draft.preferences,
        discordMode: draft.discordMode,
        discordWebhookUrl: draft.discordWebhookUrl,
      });
      await queryClient.invalidateQueries({ queryKey: PREFERENCES_KEY });
      toast.show('Notification settings saved', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not save notification settings.'), 'error');
    } finally {
      setSaving(false);
    }
  };

  const cellClass = 'flex w-16 shrink-0 items-center justify-center';

  return (
    <Card className="max-w-[560px]">
      <CardHeader>
        <CardTitle>Notifications</CardTitle>
      </CardHeader>
      <CardBody className="flex flex-col gap-4">
        {query.isError && !draft ? (
          <p className="text-[13px] text-danger">
            {apiErrorMessage(query.error, 'Could not load your notification settings.')}
          </p>
        ) : query.isLoading || !draft ? (
          <p className="text-[13px] text-tx3">Loading…</p>
        ) : (
          <>
            <p className="text-[13px] text-tx3">
              Choose which notifications are delivered to each channel.
            </p>

            {emailDisabled && (
              <p className="text-[12px] text-tx4">
                Confirm an email address on your profile to enable email delivery.
              </p>
            )}

            <div>
              <div className="flex items-center border-b border-bd2 pb-1.5">
                <span className="flex-1 text-[12px] font-medium text-tx4">Notification</span>
                <span className={`${cellClass} text-[12px] font-medium text-tx4`}>Email</span>
                <span className={`${cellClass} text-[12px] font-medium text-tx4`}>Discord</span>
              </div>
              {draft.preferences.map((p: NotificationPreferenceItemModel) => {
                const label = TYPE_LABELS[p.type];
                const title = label?.title ?? humanize(p.type);
                return (
                  <div
                    key={p.type}
                    className="flex items-center border-b border-bd2 py-2.5 last:border-0"
                  >
                    <div className="min-w-0 flex-1 pr-3">
                      <div className="text-[13px] text-tx1">{title}</div>
                      {label && (
                        <div className="mt-0.5 text-[12px] text-tx4">{label.description}</div>
                      )}
                    </div>
                    <div className={cellClass}>
                      <input
                        type="checkbox"
                        className="h-4 w-4 accent-gold disabled:opacity-40"
                        aria-label={`${title} — Email`}
                        checked={p.email}
                        // A ticked box stays editable even when the channel is unavailable.
                        disabled={emailDisabled && !p.email}
                        onChange={(e) => setChannel(p.type, 'email', e.target.checked)}
                      />
                    </div>
                    <div className={cellClass}>
                      <input
                        type="checkbox"
                        className="h-4 w-4 accent-gold disabled:opacity-40"
                        aria-label={`${title} — Discord`}
                        checked={p.discord}
                        disabled={discordUnavailable && !p.discord}
                        onChange={(e) => setChannel(p.type, 'discord', e.target.checked)}
                      />
                    </div>
                  </div>
                );
              })}
            </div>

            <div className="flex flex-col gap-2 border-t border-bd2 pt-4">
              <span className="text-[12px] font-medium text-tx2">Discord delivery</span>
              <SegmentedControl
                segments={[
                  { value: DISCORD_DM, label: 'Direct message' },
                  { value: DISCORD_WEBHOOK, label: 'Webhook' },
                ]}
                value={draft.discordMode}
                onChange={setDiscordMode}
              />
              {draft.discordMode === DISCORD_DM ? (
                <p className="text-[12px] text-tx4">
                  {server?.discordLinked
                    ? 'The bot will DM your linked Discord account.'
                    : 'Link a Discord account on your profile to receive DMs.'}
                </p>
              ) : (
                <div className="flex flex-col gap-1.5">
                  <input
                    type="url"
                    value={draft.discordWebhookUrl ?? ''}
                    onChange={(e) =>
                      setDraft((d) => (d ? { ...d, discordWebhookUrl: e.target.value || null } : d))
                    }
                    placeholder="https://discord.com/api/webhooks/…"
                    className="rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1"
                  />
                  <p className="text-[12px] text-tx4">
                    Create a webhook in your Discord server (Server Settings → Integrations →
                    Webhooks) and paste its URL.
                  </p>
                </div>
              )}
            </div>

            <div className="flex items-center justify-end gap-2 pt-1">
              <Button onClick={() => server && setDraft(server)} disabled={saving}>
                Cancel
              </Button>
              <Button variant="primary" onClick={save} disabled={saving}>
                {saving ? 'Saving…' : 'Save'}
              </Button>
            </div>
          </>
        )}
      </CardBody>
    </Card>
  );
}
