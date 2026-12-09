import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate } from '@tanstack/react-router';
import { useAuth } from '@/lib/auth/AuthContext';
import { apiErrorMessage } from '@/api/http';
import { Spinner } from '@/components/app/Spinner';
import { Button } from '@/components/app/Button';
import { providerLabel } from '@/components/app/badgeTokens';
import { GogLinkPanel } from './GogLinkPanel';
import { startProviderLink, useInvalidateIntegrations, type RedirectProvider } from './api';

type LinkedRoleProvider = RedirectProvider | 'GOG';

/**
 * Discord's Linked Roles "verification URL" lands here. The user signs in, then links the provider
 * in this tab; the provider's callback finishes the link and the role-connection metadata follows.
 */
export function LinkedRoleScreen({ provider }: { provider: LinkedRoleProvider }) {
  const { status, isDemo, retry } = useAuth();
  // Read once: useLocation already reports /login while this screen is still mounted.
  const [returnUrl] = useState(useLocation().pathname);
  const navigate = useNavigate();
  const invalidateIntegrations = useInvalidateIntegrations();
  const [error, setError] = useState<string | null>(null);
  const [gogLinked, setGogLinked] = useState(false);
  const startedRef = useRef(false);
  const label = providerLabel(provider);

  useEffect(() => {
    if (startedRef.current) return;
    if (status === 'anonymous') {
      startedRef.current = true;
      void navigate({ to: '/login', search: { returnUrl }, replace: true });
      return;
    }
    if (status !== 'authenticated' || isDemo || provider === 'GOG') return;
    startedRef.current = true;
    startProviderLink(provider, { sameTab: true }).catch((e: unknown) =>
      setError(apiErrorMessage(e, `Could not start the ${label} link.`)),
    );
  }, [status, isDemo, provider, label, returnUrl, navigate]);

  let body;
  if (status === 'unavailable') {
    body = (
      <div className="flex flex-col items-center gap-3">
        <p className="text-[13px] text-tx3">Can’t reach the server.</p>
        <Button onClick={retry}>Try again</Button>
      </div>
    );
  } else if (isDemo) {
    body = <p className="text-[13px] text-danger">Account linking is unavailable in demo mode.</p>;
  } else if (error) {
    body = <p className="text-[13px] text-danger">{error}</p>;
  } else if (provider === 'GOG' && status === 'authenticated') {
    body = gogLinked ? (
      <p className="text-[13px] text-tx2">GOG account linked.</p>
    ) : (
      <div className="-mx-6 -mb-6 text-left">
        <GogLinkPanel
          onLinked={() => {
            invalidateIntegrations();
            setGogLinked(true);
          }}
          onCancel={() => void navigate({ to: '/profile' })}
        />
      </div>
    );
  } else {
    body = (
      <div className="flex justify-center">
        <Spinner label={`Opening ${label}…`} />
      </div>
    );
  }

  const done = Boolean(error) || isDemo || gogLinked;

  return (
    <div className="flex h-full items-center justify-center bg-bg p-4">
      <div className="w-[440px] rounded-panel border border-bd1 bg-sf p-6 text-center">
        <h1 className="mb-3 text-[16px] font-semibold text-tx1">Link {label} account</h1>
        {body}
        {done && (
          <Link to="/profile" className="mt-4 inline-block text-[13px]">
            Back to Profile
          </Link>
        )}
      </div>
    </div>
  );
}
