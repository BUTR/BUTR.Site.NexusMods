import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useRouter } from '@tanstack/react-router';
import { useAuth } from '@/lib/auth/AuthContext';
import { clearSteamReturnUrl, peekSteamReturnUrl, returnUrlTarget } from '@/lib/auth/returnUrl';
import {
  loginWithSteamOpenId,
  registerWithSteamOpenId,
  NeedsRegistrationError,
} from '@/lib/auth/flows';
import { Button } from '@/components/app/Button';
import { Spinner } from '@/components/app/Spinner';
import { apiErrorMessage } from '@/api/http';
import type { AccountMergeConflictModel } from '@/api/generated/model/accountMergeConflictModel';
import type { ProfileModel } from '@/api/generated/model';
import {
  completeProviderLink,
  confirmAccountMerge,
  useInvalidateIntegrations,
  type RedirectProvider,
} from './api';

type Phase =
  | { kind: 'working' }
  | { kind: 'success'; message: string }
  | { kind: 'error'; message: string }
  | { kind: 'register'; queries: Record<string, string>; ticket: string | null }
  | { kind: 'confirm'; search: Record<string, string> }
  | { kind: 'conflict'; conflict: AccountMergeConflictModel };

/**
 * Steam's callback doubles as sign-in (anonymous) and account-linking (authenticated). A Steam link
 * waits for a click: the callback URL is all an attacker needs to hand a victim, so loading it must
 * not link anything by itself. A link that conflicts with another account shows a merge dialog that
 * redeems the conflict's single-use ticket instead of re-running the provider flow.
 */
export function IntegrationCallbackScreen({ provider }: { provider: RedirectProvider }) {
  const { status, isDemo, applyProfile } = useAuth();
  const navigate = useNavigate();
  const router = useRouter();
  const invalidateIntegrations = useInvalidateIntegrations();
  const [phase, setPhase] = useState<Phase>({ kind: 'working' });
  // Stored rather than derived: a successful sign-in flips `status`, which would relabel the card.
  const [signin, setSignin] = useState<boolean | null>(null);
  const startedRef = useRef(false);
  const [returnUrl] = useState(() => (provider === 'Steam' ? peekSteamReturnUrl() : undefined));
  useEffect(() => clearSteamReturnUrl(), []);

  const goToReturnUrl = () =>
    void navigate(
      returnUrl
        ? { ...returnUrlTarget(returnUrl, router.options.parseSearch), replace: true }
        : { to: '/crash-reports', replace: true },
    );

  // ApiError.message is only "API error 400"; apiErrorMessage surfaces the server's reason.
  const onLinkError = (e: unknown) =>
    setPhase({ kind: 'error', message: apiErrorMessage(e, 'Failed to link.') });

  const finishLink = async (search: Record<string, string>) => {
    setPhase({ kind: 'working' });
    const outcome = await completeProviderLink(provider, search);
    if (outcome.linked) {
      invalidateIntegrations();
      setPhase({ kind: 'success', message: `${provider} account linked.` });
      return;
    }
    if (outcome.conflict) {
      setPhase({ kind: 'conflict', conflict: outcome.conflict });
      return;
    }
    setPhase({ kind: 'error', message: 'Failed to link.' });
  };

  useEffect(() => {
    if (status === 'loading' || startedRef.current) return;
    startedRef.current = true;

    const search = Object.fromEntries(new URLSearchParams(window.location.search));
    // Mirrors the Steam branch condition below so the card describes the flow in progress.
    setSignin(provider === 'Steam' && status === 'anonymous');

    const run = async () => {
      if (isDemo) {
        setPhase({ kind: 'error', message: 'Account linking is unavailable in demo mode.' });
        return;
      }

      if (provider === 'Steam' && status === 'anonymous') {
        try {
          const profile = await loginWithSteamOpenId(search);
          applyProfile(profile);
          goToReturnUrl();
        } catch (e) {
          if (e instanceof NeedsRegistrationError)
            setPhase({ kind: 'register', queries: search, ticket: e.registrationTicket });
          else throw e;
        }
        return;
      }

      if (status === 'anonymous') {
        setPhase({
          kind: 'error',
          message: 'Sign in first, then link the account from your Profile.',
        });
        return;
      }

      if (provider === 'Steam') {
        setPhase({ kind: 'confirm', search });
        return;
      }

      await finishLink(search);
    };

    run().catch(onLinkError);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [status]);

  const confirmMerge = (ticket: string) => {
    setPhase({ kind: 'working' });
    confirmAccountMerge(ticket)
      .then(() => {
        invalidateIntegrations();
        setPhase({ kind: 'success', message: `Accounts merged. ${provider} is now linked here.` });
      })
      .catch((e: unknown) => {
        // ApiError.message is only "API error 400"; apiErrorMessage surfaces the server's reason.
        setPhase({ kind: 'error', message: apiErrorMessage(e, 'Failed to merge the accounts.') });
      });
  };

  // A failed sign-in has no profile to return to; /profile would only bounce to the login page.
  const back =
    status === 'authenticated' ? (
      <Link to="/profile" className="text-[13px]">
        Back to Profile
      </Link>
    ) : (
      <Link to="/login" className="text-[13px]">
        Back to sign-in
      </Link>
    );

  return (
    <div className="flex h-full items-center justify-center bg-bg p-4">
      <div className="w-[440px] rounded-panel border border-bd1 bg-sf p-6">
        <h1 className="mb-3 text-center text-[16px] font-semibold text-tx1">
          {signin === null
            ? provider
            : signin
              ? `Sign in with ${provider}`
              : `Link ${provider} account`}
        </h1>

        {phase.kind === 'working' && (
          <div className="flex justify-center">
            <Spinner label={signin ? 'Signing you in…' : `Finishing the ${provider} flow…`} />
          </div>
        )}

        {phase.kind === 'success' && (
          <div className="text-center">
            <p className="mb-4 text-[13px] text-tx2">{phase.message}</p>
            {back}
          </div>
        )}

        {phase.kind === 'error' && (
          <div className="text-center">
            <p className="mb-4 text-[13px] text-danger">{phase.message}</p>
            {back}
          </div>
        )}

        {phase.kind === 'confirm' && (
          <div className="text-center">
            <p className="mb-4 text-[13px] leading-relaxed text-tx2">
              Link Steam account{' '}
              <span className="font-medium text-tx1">
                {steamIdOf(phase.search) ?? 'returned by Steam'}
              </span>{' '}
              to the BUTR account you are signed in with? Continue only if you started this from
              your Profile.
            </p>
            <div className="flex items-center justify-center gap-2">
              <Button
                variant="primary"
                onClick={() => {
                  finishLink(phase.search).catch(onLinkError);
                }}
              >
                Link Steam account
              </Button>
              <Link to="/profile" className="text-[13px]">
                Cancel
              </Link>
            </div>
          </div>
        )}

        {phase.kind === 'register' && (
          <SteamRegisterForm
            queries={phase.queries}
            ticket={phase.ticket}
            onDone={(profile) => {
              applyProfile(profile);
              goToReturnUrl();
            }}
            onError={(message) => setPhase({ kind: 'error', message })}
          />
        )}

        {phase.kind === 'conflict' && (
          <MergeConflictDialog
            provider={provider}
            conflict={phase.conflict}
            onConfirm={confirmMerge}
          />
        )}
      </div>
    </div>
  );
}

function steamIdOf(search: Record<string, string>): string | null {
  return /\/openid\/id\/(\d+)$/.exec(search['openid.claimed_id'] ?? '')?.[1] ?? null;
}

// First-time Steam sign-in: collects an email (for alerts) before creating the account.
function SteamRegisterForm({
  queries,
  ticket,
  onDone,
  onError,
}: {
  queries: Record<string, string>;
  ticket: string | null;
  onDone: (profile: ProfileModel) => void;
  onError: (message: string) => void;
}) {
  const [email, setEmail] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    if (busy) return;
    setBusy(true);
    try {
      onDone(await registerWithSteamOpenId(queries, email.trim() || null, ticket));
    } catch (e) {
      onError(apiErrorMessage(e, 'Could not create your account.'));
    }
  };

  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        void submit();
      }}
    >
      <p className="text-[13px] text-tx2">
        Welcome! Let&rsquo;s finish creating your BUTR account.
      </p>
      <label className="text-[13px] text-tx3" htmlFor="steam-register-email">
        Email <span className="text-tx4">(optional)</span>
      </label>
      <input
        id="steam-register-email"
        type="email"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        className="rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1"
        placeholder="you@example.com"
      />
      <p className="text-[12px] text-tx4">
        Used for account alerts. You can change it later in your profile.
      </p>
      <Button type="submit" variant="primary" disabled={busy}>
        {busy ? 'Creating account…' : 'Create account'}
      </Button>
    </form>
  );
}

function MergeConflictDialog({
  provider,
  conflict,
  onConfirm,
}: {
  provider: RedirectProvider;
  conflict: AccountMergeConflictModel;
  onConfirm: (ticket: string) => void;
}) {
  // Generated int64 fields are number | string; coerce once.
  const listingCount = Number(conflict.linkedListingCount);
  const staffGrantCount = Number(conflict.staffModGrantCount);
  const moduleGrantCount = Number(conflict.moduleGrantCount);
  const apiKeyCount = Number(conflict.apiKeyCount ?? 0);
  const webhookCount = Number(conflict.webhookSubscriptionCount ?? 0);
  return (
    <div>
      <p className="mb-3 text-[13px] leading-relaxed text-tx2">
        This {provider} account is already registered as a separate BUTR account. You just proved
        you control it, so it can be merged into the account you are signed in with.
      </p>

      <div className="mb-3 rounded-input border border-bd2 bg-bg px-3 py-2 text-[13px] text-tx3">
        <div className="mb-1 font-medium text-tx2">The other account brings along:</div>
        <ul className="list-inside list-disc space-y-0.5">
          <li>Identities: {conflict.integrations.join(', ') || 'none'}</li>
          <li>
            {listingCount} linked mod source{listingCount === 1 ? '' : 's'}
          </li>
          {staffGrantCount > 0 && <li>{staffGrantCount} staff mod grants</li>}
          {moduleGrantCount > 0 && <li>{moduleGrantCount} module grants</li>}
          {apiKeyCount > 0 && (
            <li>
              {apiKeyCount} API key{apiKeyCount === 1 ? '' : 's'}
            </li>
          )}
          {webhookCount > 0 && (
            <li>
              {webhookCount} webhook subscription{webhookCount === 1 ? '' : 's'}
            </li>
          )}
          {conflict.roles.length > 0 && <li>Roles: {conflict.roles.join(', ')}</li>}
        </ul>
      </div>

      {conflict.canMerge && conflict.mergeTicket ? (
        <>
          <p className="mb-4 text-[12px] text-tx4">
            Merging cannot be undone. The other account is deleted; everything it owned moves here.
          </p>
          <div className="flex items-center justify-center gap-2">
            <Button variant="primary" onClick={() => onConfirm(conflict.mergeTicket!)}>
              Merge accounts
            </Button>
            <Link to="/profile" className="text-[13px]">
              Cancel
            </Link>
          </div>
        </>
      ) : conflict.canMerge ? (
        // canMerge without a ticket (confirmation window lapsed): nothing to redeem, so retry.
        <div className="text-center">
          <p className="mb-4 text-[13px] text-tx3">
            This merge confirmation is no longer valid. Start the {provider} link again from your
            Profile to retry.
          </p>
          <Link to="/profile" className="text-[13px]">
            Back to Profile
          </Link>
        </div>
      ) : (
        <div className="text-center">
          <p className="mb-4 text-[13px] text-danger">
            Both accounts link an identity of the same type, so they cannot be merged automatically.
            Detach one of the conflicting identities first.
          </p>
          <Link to="/profile" className="text-[13px]">
            Back to Profile
          </Link>
        </div>
      )}
    </div>
  );
}
