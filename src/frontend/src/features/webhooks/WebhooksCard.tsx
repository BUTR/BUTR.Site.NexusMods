import { useId, useState } from 'react';
import { Link } from '@tanstack/react-router';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Button } from '@/components/app/Button';
import { ConfirmPanel } from '@/components/app/ConfirmPanel';
import { TextInput } from '@/components/app/TextInput';
import { UserText } from '@/components/app/UserText';
import { cn } from '@/lib/cn';
import { useToast } from '@/components/app/toast';
import { useAuth } from '@/lib/auth/AuthContext';
import {
  webhookSubscriptionsList,
  webhookSubscriptionsCreate,
  webhookSubscriptionsUpdate,
  webhookSubscriptionsDelete,
  webhookSubscriptionsDeliveries,
} from '@/api/generated/webhook-subscriptions/webhook-subscriptions';
import type { WebhookSubscriptionModel } from '@/api/generated/model/webhookSubscriptionModel';
import type { CreatedWebhookSubscriptionModel } from '@/api/generated/model/createdWebhookSubscriptionModel';
import type { WebhookDeliveryModel } from '@/api/generated/model/webhookDeliveryModel';
import { unwrap, apiErrorMessage } from '@/api/http';
import { formatUtc } from '@/api/adapters';
import { KNOWN_EVENT_TYPES, DELIVERY_STATUS_LABEL } from './eventTypes';

const SUBS_QUERY_KEY = ['/api/v1/webhook-subscriptions'] as const;

interface FormState {
  name: string;
  url: string;
  eventTypes: string[];
  secret: string;
  enabled: boolean;
}

const emptyForm: FormState = { name: '', url: '', eventTypes: [], secret: '', enabled: true };

export function WebhooksCard() {
  const toast = useToast();
  const { status } = useAuth();
  const queryClient = useQueryClient();
  const enabled = status === 'authenticated';

  const query = useQuery({
    queryKey: SUBS_QUERY_KEY,
    queryFn: () => webhookSubscriptionsList(),
    enabled,
  });
  const subs = query.data ? (unwrap<WebhookSubscriptionModel[] | null>(query.data) ?? []) : [];

  const [showCreate, setShowCreate] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [created, setCreated] = useState<CreatedWebhookSubscriptionModel | null>(null);
  const [expandedId, setExpandedId] = useState<string | null>(null);
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: SUBS_QUERY_KEY });

  const create = async (form: FormState) => {
    setBusy(true);
    try {
      const res = await webhookSubscriptionsCreate({
        name: form.name.trim(),
        url: form.url.trim(),
        eventTypes: form.eventTypes.length > 0 ? form.eventTypes : null,
        secret: form.secret.trim() || null,
      });
      setCreated(unwrap<CreatedWebhookSubscriptionModel>(res));
      setShowCreate(false);
      await invalidate();
      toast.show('Webhook created', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not create the webhook.'), 'error');
    } finally {
      setBusy(false);
    }
  };

  const update = async (id: string, form: FormState) => {
    setBusy(true);
    try {
      await webhookSubscriptionsUpdate(id, {
        name: form.name.trim(),
        url: form.url.trim(),
        enabled: form.enabled,
        eventTypes: form.eventTypes.length > 0 ? form.eventTypes : null,
      });
      setEditingId(null);
      await invalidate();
      toast.show('Webhook updated', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not update the webhook.'), 'error');
    } finally {
      setBusy(false);
    }
  };

  const toggleEnabled = async (sub: WebhookSubscriptionModel) => {
    setBusy(true);
    try {
      await webhookSubscriptionsUpdate(sub.subscriptionId, {
        name: sub.name,
        url: sub.url,
        enabled: !sub.enabled,
        eventTypes: sub.eventTypes.length > 0 ? sub.eventTypes : null,
      });
      await invalidate();
      toast.show(sub.enabled ? 'Webhook disabled' : 'Webhook enabled', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not update the webhook.'), 'error');
    } finally {
      setBusy(false);
    }
  };

  const remove = async (sub: WebhookSubscriptionModel) => {
    setBusy(true);
    try {
      await webhookSubscriptionsDelete(sub.subscriptionId);
      setConfirmDeleteId(null);
      setCreated((c) => (c?.subscriptionId === sub.subscriptionId ? null : c));
      if (expandedId === sub.subscriptionId) setExpandedId(null);
      await invalidate();
      toast.show('Webhook deleted', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not delete the webhook.'), 'error');
    } finally {
      setBusy(false);
    }
  };

  const copy = async (value: string) => {
    try {
      await navigator.clipboard.writeText(value);
      toast.show('Copied to clipboard', 'success');
    } catch {
      toast.show('Could not copy — select and copy manually.', 'error');
    }
  };

  if (!enabled) {
    return (
      <Card className="max-w-[560px]">
        <CardHeader>
          <CardTitle>Webhooks</CardTitle>
        </CardHeader>
        <CardBody>
          <p className="text-[13px] text-tx3">Sign in to register webhook endpoints.</p>
        </CardBody>
      </Card>
    );
  }

  return (
    <Card className="max-w-[560px]">
      <CardHeader
        actions={
          !showCreate && (
            <Button
              variant="primary"
              onClick={() => {
                setShowCreate(true);
                setEditingId(null);
              }}
            >
              New webhook
            </Button>
          )
        }
      >
        <CardTitle>Webhooks</CardTitle>
      </CardHeader>
      <CardBody className="flex flex-col gap-4">
        <p className="text-[13px] text-tx3">
          We POST crash events to your endpoint, signed with your secret. See signature verification
          in the{' '}
          <Link to="/developer" className="text-gold-tx hover:underline">
            Developer guide
          </Link>
          .
        </p>

        {created && (
          <div className="rounded-input border border-gold bg-goldbg px-3 py-3">
            <div className="text-[12px] font-medium text-tx1">
              Save this signing secret now — it is shown only once.
            </div>
            <div className="mt-2 flex items-center gap-2">
              <code className="min-w-0 flex-1 overflow-x-auto rounded bg-sf px-2 py-1.5 font-mono text-[12px] text-tx1">
                {created.secret}
              </code>
              <Button variant="primary" onClick={() => copy(created.secret)}>
                Copy
              </Button>
            </div>
            <div className="mt-2 text-right">
              <Button variant="ghost" onClick={() => setCreated(null)}>
                Done
              </Button>
            </div>
          </div>
        )}

        {showCreate && (
          <SubscriptionForm
            mode="create"
            busy={busy}
            onSubmit={create}
            onCancel={() => setShowCreate(false)}
          />
        )}

        {query.isLoading ? (
          <p className="text-[13px] text-tx3">Loading…</p>
        ) : query.isError ? (
          <p className="text-[13px] text-danger">
            {apiErrorMessage(query.error, 'Could not load your webhooks.')}
          </p>
        ) : subs.length === 0 && !showCreate ? (
          <p className="text-[13px] text-tx4">No webhooks yet.</p>
        ) : (
          <div className="flex flex-col">
            {subs.map((sub) => (
              <div key={sub.subscriptionId} className="border-b border-bd2 py-3 last:border-0">
                {editingId === sub.subscriptionId ? (
                  <SubscriptionForm
                    mode="edit"
                    busy={busy}
                    initial={{
                      name: sub.name,
                      url: sub.url,
                      eventTypes: sub.eventTypes,
                      secret: '',
                      enabled: sub.enabled,
                    }}
                    onSubmit={(form) => update(sub.subscriptionId, form)}
                    onCancel={() => setEditingId(null)}
                  />
                ) : (
                  <>
                    <div className="flex items-start gap-2">
                      <div className="min-w-0 flex-1">
                        <div className="flex min-w-0 items-center gap-2">
                          <UserText className="text-[13px] text-tx1">{sub.name}</UserText>
                          <StatusPill
                            enabled={sub.enabled}
                            failures={Number(sub.consecutiveFailures)}
                          />
                        </div>
                        <UserText className="mt-0.5 block font-mono text-[12px] text-tx3">
                          {sub.url}
                        </UserText>
                        <div className="mt-0.5 wrap-break-word text-[11px] text-tx4">
                          {sub.eventTypes.length === 0 ? 'All events' : sub.eventTypes.join(', ')}
                        </div>
                      </div>
                    </div>
                    <div className="mt-2 flex flex-wrap items-center gap-1.5">
                      <Button
                        aria-label={`${sub.enabled ? 'Disable' : 'Enable'} ${sub.name}`}
                        onClick={() => toggleEnabled(sub)}
                        disabled={busy}
                      >
                        {sub.enabled ? 'Disable' : 'Enable'}
                      </Button>
                      <Button
                        aria-label={`Edit ${sub.name}`}
                        onClick={() => {
                          setEditingId(sub.subscriptionId);
                          setShowCreate(false);
                          setConfirmDeleteId(null);
                        }}
                        disabled={busy}
                      >
                        Edit
                      </Button>
                      <Button
                        aria-expanded={expandedId === sub.subscriptionId}
                        onClick={() =>
                          setExpandedId(
                            expandedId === sub.subscriptionId ? null : sub.subscriptionId,
                          )
                        }
                      >
                        {expandedId === sub.subscriptionId ? 'Hide deliveries' : 'Deliveries'}
                      </Button>
                      <Button
                        variant="danger"
                        aria-label={`Delete ${sub.name}`}
                        aria-expanded={confirmDeleteId === sub.subscriptionId}
                        onClick={() => setConfirmDeleteId(sub.subscriptionId)}
                        disabled={busy || confirmDeleteId === sub.subscriptionId}
                      >
                        Delete
                      </Button>
                    </div>
                    {confirmDeleteId === sub.subscriptionId && (
                      <ConfirmPanel
                        className="mt-2"
                        title={
                          <>
                            Delete{' '}
                            <span className="flex min-w-0">
                              <UserText>{sub.name}</UserText>?
                            </span>
                          </>
                        }
                        confirmLabel={busy ? 'Deleting…' : 'Delete webhook'}
                        busy={busy}
                        onConfirm={() => void remove(sub)}
                        onCancel={() => setConfirmDeleteId(null)}
                      >
                        <p>Events stop being sent to this endpoint. This cannot be undone.</p>
                      </ConfirmPanel>
                    )}
                    {expandedId === sub.subscriptionId && (
                      <DeliveriesList subscriptionId={sub.subscriptionId} enabled={enabled} />
                    )}
                  </>
                )}
              </div>
            ))}
          </div>
        )}
      </CardBody>
    </Card>
  );
}

function StatusPill({ enabled, failures }: { enabled: boolean; failures: number }) {
  const pill = 'shrink-0 whitespace-nowrap rounded-pill px-1.5 py-0.5 text-[11px]';
  if (!enabled) return <span className={cn(pill, 'bg-hl text-tx3')}>Disabled</span>;
  if (failures > 0)
    return (
      <span className={cn(pill, 'bg-danger-bg text-danger')}>
        {failures} recent failure{failures === 1 ? '' : 's'}
      </span>
    );
  return <span className={cn(pill, 'bg-goldbg text-gold-tx')}>Active</span>;
}

function SubscriptionForm({
  mode,
  initial,
  busy,
  onSubmit,
  onCancel,
}: {
  mode: 'create' | 'edit';
  initial?: FormState;
  busy: boolean;
  onSubmit: (form: FormState) => void;
  onCancel: () => void;
}) {
  const [form, setForm] = useState<FormState>(initial ?? emptyForm);

  const toggleType = (value: string, checked: boolean) =>
    setForm((f) => ({
      ...f,
      eventTypes: checked ? [...f.eventTypes, value] : f.eventTypes.filter((t) => t !== value),
    }));

  const canSubmit = form.name.trim().length > 0 && form.url.trim().length > 0 && !busy;

  return (
    <div className="flex flex-col gap-3 rounded-input border border-bd3 bg-bg px-3 py-3">
      <label className="flex flex-col gap-1">
        <span className="text-[12px] text-tx4">Name</span>
        <TextInput
          value={form.name}
          onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))}
          placeholder="e.g. my triage bot"
          maxLength={256}
        />
      </label>
      <label className="flex flex-col gap-1">
        <span className="text-[12px] text-tx4">Endpoint URL (https)</span>
        <TextInput
          type="url"
          mono
          value={form.url}
          onChange={(e) => setForm((f) => ({ ...f, url: e.target.value }))}
          placeholder="https://example.com/butr-webhook"
        />
      </label>

      <div className="flex flex-col gap-1.5">
        <span className="text-[12px] text-tx4">
          Events (none selected = all events, current and future)
        </span>
        {KNOWN_EVENT_TYPES.map((t) => (
          <label key={t.value} className="flex items-start gap-2">
            <input
              type="checkbox"
              className="mt-0.5 h-4 w-4 accent-gold"
              checked={form.eventTypes.includes(t.value)}
              onChange={(e) => toggleType(t.value, e.target.checked)}
            />
            <span>
              <span className="text-[13px] text-tx1">{t.label}</span>
              <span className="ml-1.5 font-mono text-[11px] text-tx4">{t.value}</span>
              <span className="block text-[11px] text-tx4">{t.description}</span>
            </span>
          </label>
        ))}
      </div>

      {mode === 'create' ? (
        <label className="flex flex-col gap-1">
          <span className="text-[12px] text-tx4">
            Signing secret (optional — leave blank to generate one)
          </span>
          <TextInput
            mono
            value={form.secret}
            onChange={(e) => setForm((f) => ({ ...f, secret: e.target.value }))}
            placeholder="min 16 characters"
          />
        </label>
      ) : (
        <label className="flex items-center gap-2">
          <input
            type="checkbox"
            className="h-4 w-4 accent-gold"
            checked={form.enabled}
            onChange={(e) => setForm((f) => ({ ...f, enabled: e.target.checked }))}
          />
          <span className="text-[13px] text-tx2">Enabled</span>
        </label>
      )}

      <div className="flex items-center justify-end gap-2 pt-1">
        <Button onClick={onCancel} disabled={busy}>
          Cancel
        </Button>
        <Button variant="primary" onClick={() => onSubmit(form)} disabled={!canSubmit}>
          {busy ? 'Saving…' : mode === 'create' ? 'Create' : 'Save'}
        </Button>
      </div>
    </div>
  );
}

function DeliveriesList({ subscriptionId, enabled }: { subscriptionId: string; enabled: boolean }) {
  const query = useQuery({
    queryKey: [`/api/v1/webhook-subscriptions/${subscriptionId}/deliveries`],
    queryFn: () => webhookSubscriptionsDeliveries(subscriptionId, { limit: 20 }),
    enabled,
  });
  const deliveries = query.data ? (unwrap<WebhookDeliveryModel[] | null>(query.data) ?? []) : [];

  return (
    <div className="mt-3 rounded-input border border-bd2 bg-bg px-3 py-2">
      {query.isLoading ? (
        <p className="text-[12px] text-tx4">Loading deliveries…</p>
      ) : query.isError ? (
        <div className="flex flex-wrap items-center gap-2">
          <p className="text-[12px] text-danger">
            {apiErrorMessage(query.error, 'Could not load deliveries.')}
          </p>
          <Button variant="ghost" onClick={() => void query.refetch()} disabled={query.isFetching}>
            {query.isFetching ? 'Retrying…' : 'Retry'}
          </Button>
        </div>
      ) : deliveries.length === 0 ? (
        <p className="text-[12px] text-tx4">No deliveries yet.</p>
      ) : (
        <div className="flex flex-col">
          {deliveries.map((d) => (
            <DeliveryRow key={d.deliveryId} delivery={d} />
          ))}
        </div>
      )}
    </div>
  );
}

function DeliveryRow({ delivery: d }: { delivery: WebhookDeliveryModel }) {
  const [open, setOpen] = useState(false);
  const errorId = useId();
  return (
    <div className="border-b border-bd2 py-1.5 text-[12px] last:border-0">
      <div className="flex items-baseline gap-2">
        <span className="w-20 shrink-0 text-tx2">
          {DELIVERY_STATUS_LABEL[d.status] ?? d.status}
        </span>
        <span className="w-40 shrink-0 truncate font-mono text-tx4" title={d.eventType}>
          {d.eventType}
        </span>
        <span className="shrink-0 text-tx4">{formatUtc(d.createdAt)}</span>
        {d.lastError ? (
          <button
            type="button"
            title={d.lastError}
            aria-expanded={open}
            aria-controls={errorId}
            onClick={() => setOpen((v) => !v)}
            className="min-w-0 flex-1 truncate text-left text-danger hover:underline"
          >
            {d.lastError}
          </button>
        ) : (
          <span className="flex-1" />
        )}
        {Number(d.attempts) > 1 && <span className="shrink-0 text-tx4">×{d.attempts}</span>}
      </div>
      {d.lastError && open && (
        <pre
          id={errorId}
          className="mt-1 whitespace-pre-wrap wrap-anywhere rounded-input bg-sf px-2 py-1.5 font-mono text-[11px] text-danger"
        >
          {d.lastError}
        </pre>
      )}
    </div>
  );
}
