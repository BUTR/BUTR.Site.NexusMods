import { useRef, useState } from 'react';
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
import { apiKeysList, apiKeysCreate, apiKeysRevoke } from '@/api/generated/api-keys/api-keys';
import type { ApiKeyModel } from '@/api/generated/model/apiKeyModel';
import type { CreatedApiKeyModel } from '@/api/generated/model/createdApiKeyModel';
import { unwrap, apiErrorMessage } from '@/api/http';
import { formatUtc } from '@/api/adapters';

const KEYS_QUERY_KEY = ['/api/v1/user/api-keys'] as const;

export function ApiKeysCard() {
  const toast = useToast();
  const { status } = useAuth();
  const queryClient = useQueryClient();
  const enabled = status === 'authenticated';

  const query = useQuery({
    queryKey: KEYS_QUERY_KEY,
    queryFn: () => apiKeysList(),
    enabled,
  });
  const keys = query.data ? (unwrap<ApiKeyModel[] | null>(query.data) ?? []) : [];

  const [name, setName] = useState('');
  const [creating, setCreating] = useState(false);
  // State lags a fast double Enter by a render; the ref blocks the second request synchronously.
  const creatingRef = useRef(false);
  const [confirmId, setConfirmId] = useState<string | null>(null);
  const [revokingId, setRevokingId] = useState<string | null>(null);
  const [created, setCreated] = useState<CreatedApiKeyModel | null>(null);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: KEYS_QUERY_KEY });

  const create = async () => {
    const trimmed = name.trim();
    if (!trimmed || creatingRef.current) return;
    creatingRef.current = true;
    setCreating(true);
    try {
      const res = await apiKeysCreate({ name: trimmed });
      setCreated(unwrap<CreatedApiKeyModel>(res));
      setName('');
      await invalidate();
      toast.show('API key created', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not create the API key.'), 'error');
    } finally {
      creatingRef.current = false;
      setCreating(false);
    }
  };

  const revoke = async (key: ApiKeyModel) => {
    setRevokingId(key.id);
    try {
      await apiKeysRevoke(key.id);
      setConfirmId(null);
      setCreated((c) => (c?.id === key.id ? null : c));
      await invalidate();
      toast.show('API key revoked', 'success');
    } catch (e) {
      toast.show(apiErrorMessage(e, 'Could not revoke the API key.'), 'error');
    } finally {
      setRevokingId(null);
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
          <CardTitle>API keys</CardTitle>
        </CardHeader>
        <CardBody>
          <p className="text-[13px] text-tx3">Sign in to create machine API keys.</p>
        </CardBody>
      </Card>
    );
  }

  return (
    <Card className="max-w-[560px]">
      <CardHeader>
        <CardTitle>API keys</CardTitle>
      </CardHeader>
      <CardBody className="flex flex-col gap-4">
        <p className="text-[13px] text-tx3">
          Keys let a bot or script call the API on your behalf. A key inherits your access and works
          across every community you can reach. See the{' '}
          <Link to="/developer" className="text-gold-tx hover:underline">
            Developer guide
          </Link>
          .
        </p>

        {created && (
          <div className="rounded-input border border-gold bg-goldbg px-3 py-3">
            <div className="text-[12px] font-medium text-tx1">
              Copy your new key now — it is shown only once.
            </div>
            <div className="mt-2 flex items-center gap-2">
              <code className="min-w-0 flex-1 overflow-x-auto rounded bg-sf px-2 py-1.5 font-mono text-[12px] text-tx1">
                {created.key}
              </code>
              <Button variant="primary" onClick={() => copy(created.key)}>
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

        <form
          className="flex items-end gap-2"
          onSubmit={(e) => {
            e.preventDefault();
            void create();
          }}
        >
          <label className="flex flex-1 flex-col gap-1">
            <span className="text-[12px] text-tx4">New key name</span>
            <TextInput
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="e.g. triage-bot"
              maxLength={256}
            />
          </label>
          <Button type="submit" variant="primary" disabled={creating || !name.trim()}>
            {creating ? 'Creating…' : 'Create key'}
          </Button>
        </form>

        <div>
          {query.isLoading ? (
            <p className="text-[13px] text-tx3">Loading…</p>
          ) : query.isError ? (
            <p className="text-[13px] text-danger">
              {apiErrorMessage(query.error, 'Could not load your API keys.')}
            </p>
          ) : keys.length === 0 ? (
            <p className="text-[13px] text-tx4">No API keys yet.</p>
          ) : (
            <div>
              <div className="flex items-center border-b border-bd2 pb-1.5 text-[12px] font-medium text-tx4">
                <span className="flex-1">Name</span>
                <span className="w-28">Prefix</span>
                <span className="w-28">Last used</span>
                <span className="w-20 text-right">Action</span>
              </div>
              {keys.map((key) => {
                const revoked = !!key.revokedAt;
                const confirming = confirmId === key.id;
                return (
                  <div key={key.id} className="border-b border-bd2 py-2.5 last:border-0">
                    <div className="flex items-center text-[13px]">
                      <div className="min-w-0 flex-1 pr-2">
                        <UserText
                          className={cn('block', revoked ? 'text-tx4 line-through' : 'text-tx1')}
                        >
                          {key.name}
                        </UserText>
                        <div className="text-[11px] text-tx4">
                          Created {formatUtc(key.createdAt)}
                          {revoked && ` · revoked ${formatUtc(key.revokedAt!)}`}
                        </div>
                      </div>
                      <span className="w-28 shrink-0 truncate font-mono text-[12px] text-tx3">
                        {key.keyPrefix}…
                      </span>
                      <span className="w-28 shrink-0 text-[12px] text-tx3">
                        {key.lastUsedAt ? formatUtc(key.lastUsedAt) : 'Never'}
                      </span>
                      <div className="w-20 shrink-0 text-right">
                        {revoked ? (
                          <span className="text-[12px] text-tx4">Revoked</span>
                        ) : (
                          <Button
                            variant="danger"
                            aria-label={`Revoke ${key.name}`}
                            aria-expanded={confirming}
                            onClick={() => setConfirmId(key.id)}
                            disabled={confirming || revokingId !== null}
                          >
                            Revoke
                          </Button>
                        )}
                      </div>
                    </div>
                    {confirming && !revoked && (
                      <ConfirmPanel
                        className="mt-2"
                        title={
                          <>
                            Revoke{' '}
                            <span className="flex min-w-0">
                              <UserText>{key.name}</UserText>?
                            </span>
                          </>
                        }
                        confirmLabel={revokingId === key.id ? 'Revoking…' : 'Revoke key'}
                        busy={revokingId === key.id}
                        onConfirm={() => void revoke(key)}
                        onCancel={() => setConfirmId(null)}
                      >
                        <p>
                          Anything using this key stops working immediately. This cannot be undone.
                        </p>
                      </ConfirmPanel>
                    )}
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </CardBody>
    </Card>
  );
}
