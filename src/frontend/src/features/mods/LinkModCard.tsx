import { Download } from 'lucide-react';
import { useId, useState } from 'react';
import { Link } from '@tanstack/react-router';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Button } from '@/components/app/Button';
import { TextInput } from '@/components/app/TextInput';
import { useAuth } from '@/lib/auth/AuthContext';
import { cn } from '@/lib/cn';
import {
  MOD_PROVIDERS,
  providerAvailable,
  providerPlaceholder,
  type ModProviderDef,
} from './providers';

interface LinkedState {
  nexusMods: boolean;
  steam: boolean;
  github: boolean;
}

export function LinkModCard({
  linked,
  onLink,
  onImportAll,
}: {
  linked: LinkedState;
  onLink: (def: ModProviderDef, id: string) => void;
  onImportAll: (def: ModProviderDef) => void;
}) {
  const { tenantId } = useAuth();
  const inputId = useId();
  const errorId = useId();
  const [provider, setProvider] = useState(MOD_PROVIDERS[0]);
  const [url, setUrl] = useState('');
  const [error, setError] = useState<string | null>(null);

  const available = providerAvailable(provider, linked);
  const canImport = provider.provider !== 'GitHubRepository';

  const submit = () => {
    if (!available || !url) return;
    const result = provider.parse(url, tenantId);
    if ('error' in result) {
      setError(result.error);
      return;
    }
    setError(null);
    onLink(provider, result.id);
    setUrl('');
  };

  return (
    <Card className="max-w-[860px]">
      <CardHeader>
        <CardTitle>Link a mod</CardTitle>
      </CardHeader>
      <CardBody className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center gap-2" role="group" aria-label="Provider">
          <span className="text-[13px] text-tx3">From:</span>
          {MOD_PROVIDERS.map((p) => {
            const ok = providerAvailable(p, linked);
            return (
              <button
                key={p.provider}
                type="button"
                disabled={!ok}
                aria-pressed={p.provider === provider.provider}
                title={ok ? undefined : `${p.label} account not linked`}
                onClick={() => {
                  setProvider(p);
                  setError(null);
                }}
                className={cn(
                  'rounded-pill border px-2.5 py-1 text-[13px]',
                  p.provider === provider.provider
                    ? 'border-gold bg-goldbg text-gold-tx'
                    : 'border-bd3 text-tx3 hover:bg-hl',
                  !ok && 'cursor-not-allowed opacity-40',
                )}
              >
                {p.label}
              </button>
            );
          })}
        </div>

        <form
          className="flex flex-col gap-1.5"
          onSubmit={(e) => {
            e.preventDefault();
            submit();
          }}
        >
          <label htmlFor={inputId} className="text-[12px] text-tx3">
            {provider.label} URL or id
          </label>
          <div className="flex flex-wrap items-center gap-2">
            <TextInput
              id={inputId}
              className="min-w-0 flex-1"
              placeholder={providerPlaceholder(provider, tenantId)}
              value={url}
              disabled={!available}
              aria-invalid={error ? true : undefined}
              aria-describedby={error ? errorId : undefined}
              onChange={(e) => setUrl(e.target.value)}
            />
            <Button type="submit" variant="primary" disabled={!available || !url}>
              Link
            </Button>
            {canImport && available && (
              <Button variant="secondary" onClick={() => onImportAll(provider)}>
                <Download size={14} />
                Import all from {provider.label}
              </Button>
            )}
          </div>
        </form>

        {error && (
          <div id={errorId} role="alert" className="text-[12px] text-danger">
            {error}
          </div>
        )}
        {!available ? (
          <div className="text-[12px] text-tx4">
            {provider.label} unavailable — account not linked.{' '}
            <Link to="/profile">Manage integrations</Link>.
          </div>
        ) : (
          <div className="text-[12px] text-tx4">
            Paste a {provider.label} URL to link it as an internal mod.
          </div>
        )}
      </CardBody>
    </Card>
  );
}
