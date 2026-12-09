import { Circle, CircleCheck, CircleDot } from 'lucide-react';
import { cn } from '@/lib/cn';
import { useState, useEffect, useRef, useCallback } from 'react';
import { useNavigate, useRouter, useSearch, Link } from '@tanstack/react-router';
import { useAuth } from '@/lib/auth/AuthContext';
import {
  loginWithApiKey,
  registerWithApiKey,
  getSteamOpenIdRedirectUrl,
  startNexusModsSso,
  NeedsRegistrationError,
  type SsoHandle,
} from '@/lib/auth/flows';
import type { ProfileModel } from '@/api/generated/model';
import { ROLES, type RoleName } from '@/lib/auth/roles';
import { returnUrlTarget, stashSteamReturnUrl } from '@/lib/auth/returnUrl';
import { ApiError, apiErrorMessage, rateLimitMessage } from '@/api/http';
import { config } from '@/lib/config';
import { publicUrl } from '@/lib/publicUrl';

/** The staff levels the demo can sign in as; plain `user` is the default "Try the demo" button. */
const DEMO_ROLES: { role: RoleName; label: string }[] = [
  { role: ROLES.moderator, label: 'moderator' },
  { role: ROLES.administrator, label: 'administrator' },
];

type Mode = 'chooser' | 'sso' | 'apikey' | 'register';

// Only a refusal reads as a bad key; throttling and outages say what they are.
function signInErrorMessage(e: unknown, refused: string): string {
  if (e instanceof ApiError) {
    if (e.status === 429) return rateLimitMessage(e);
    if (e.status === 0 || e.status >= 500)
      return apiErrorMessage(e, 'Sign-in is unavailable right now. Try again later.');
  }
  return refused;
}

export function LoginScreen() {
  const { demoLogin, applyProfile, status } = useAuth();
  const navigate = useNavigate();
  const router = useRouter();
  const { returnUrl } = useSearch({ from: '/login' });
  const [mode, setMode] = useState<Mode>('chooser');
  const [error, setError] = useState<string | null>(null);
  // Set when a first-time NexusMods identity needs to register (collects an email).
  const [registerApiKey, setRegisterApiKey] = useState<string | null>(null);

  // returnUrl keeps its query (a notification's ?fp=…).
  const goBack = useCallback(
    (replace: boolean) => {
      if (!returnUrl) return navigate({ to: '/crash-reports', replace });
      return navigate({ ...returnUrlTarget(returnUrl, router.options.parseSearch), replace });
    },
    [returnUrl, navigate, router],
  );
  const finish = () => goBack(false);

  // An already-authenticated session landing on /login redirects instead of seeing the form.
  useEffect(() => {
    if (status === 'authenticated') void goBack(true);
  }, [status, goBack]);

  const startRegistration = (apiKey: string) => {
    setError(null);
    setRegisterApiKey(apiKey);
    setMode('register');
  };

  return (
    <div className="flex h-full items-center justify-center bg-bg p-4">
      <div className="w-[400px] rounded-panel border border-bd1 bg-sf p-6 shadow-card">
        <div className="mb-5 flex flex-col items-center gap-2 text-center">
          <img src={publicUrl('favicon.svg')} alt="BUTR" className="h-12 w-12" />
          <h1 className="text-[20px] font-semibold text-tx1">Sign in to BUTR</h1>
          <p className="text-[13px] text-tx3">Mod Author Tools</p>
        </div>

        {error && (
          <div
            role="alert"
            className="mb-3 rounded-input border border-danger-bd bg-danger-bg px-3 py-2 text-[13px] text-danger"
          >
            {error}
          </div>
        )}

        {mode === 'chooser' && (
          <div className="flex flex-col gap-2.5">
            <button
              type="button"
              onClick={() => {
                setError(null);
                setMode('sso');
              }}
              className="h-10 rounded-input bg-[#db8e34] px-4 text-[14px] font-medium text-[#1e1308] transition-[filter] hover:brightness-95 active:brightness-90"
            >
              Log in via Nexus Mods
            </button>
            <button
              type="button"
              onClick={async () => {
                setError(null);
                try {
                  const url = await getSteamOpenIdRedirectUrl();
                  stashSteamReturnUrl(returnUrl);
                  window.location.href = url;
                } catch (e) {
                  setError(apiErrorMessage(e, 'Could not start Steam sign-in.'));
                }
              }}
              className="h-10 rounded-input bg-[#1b2838] px-4 text-[14px] font-medium text-white transition-[filter] hover:brightness-125 active:brightness-110"
            >
              Log in via Steam
            </button>
            {config.demoEnabled && (
              <>
                <button
                  type="button"
                  onClick={() => {
                    demoLogin();
                    finish();
                  }}
                  className="h-10 rounded-input border border-gold px-4 text-[14px] font-medium text-gold-tx transition-colors hover:bg-goldbg"
                >
                  Try the demo
                </button>
                {/* Moderation/Administration are role-gated, so the demo also offers staff logins. */}
                <div className="flex items-center justify-center gap-1 text-[12px] text-tx4">
                  <span>or as</span>
                  {DEMO_ROLES.map((r) => (
                    <button
                      key={r.role}
                      type="button"
                      onClick={() => {
                        demoLogin(r.role);
                        finish();
                      }}
                      className="rounded-[6px] px-1.5 py-0.5 text-gold-tx transition-colors hover:bg-goldbg"
                    >
                      {r.label}
                    </button>
                  ))}
                </div>
              </>
            )}
            <button
              type="button"
              onClick={() => setMode('apikey')}
              className="mt-1 text-[12px] text-tx4 hover:text-gold-tx"
            >
              Use a Nexus Mods API key instead
            </button>
            <p className="mt-2 text-center text-[12px] text-tx4">
              Localization tools work signed-out — <Link to="/localization">open them</Link>.
            </p>
          </div>
        )}

        {mode === 'sso' && (
          <SsoFlow
            onDone={(profile) => {
              applyProfile(profile);
              finish();
            }}
            onNeedsRegistration={startRegistration}
            onError={setError}
            onCancel={() => setMode('chooser')}
          />
        )}

        {mode === 'apikey' && (
          <ApiKeyFlow
            onDone={(profile) => {
              applyProfile(profile);
              finish();
            }}
            onNeedsRegistration={startRegistration}
            onError={setError}
            onCancel={() => setMode('chooser')}
          />
        )}

        {mode === 'register' && registerApiKey && (
          <RegisterFlow
            apiKey={registerApiKey}
            onDone={(profile) => {
              applyProfile(profile);
              finish();
            }}
            onError={setError}
            onCancel={() => {
              setRegisterApiKey(null);
              setMode('chooser');
            }}
          />
        )}
      </div>
    </div>
  );
}

const SSO_STEPS = ['Initializing SSO', 'Open Nexus Mods', 'Authorise', 'Finalizing'];

function SsoFlow({
  onDone,
  onNeedsRegistration,
  onError,
  onCancel,
}: {
  onDone: (p: ProfileModel) => void;
  onNeedsRegistration: (apiKey: string) => void;
  onError: (m: string) => void;
  onCancel: () => void;
}) {
  const [step, setStep] = useState(0);
  const [authorizeUrl, setAuthorizeUrl] = useState<string | null>(null);
  const handleRef = useRef<SsoHandle | null>(null);

  useEffect(() => {
    const handle = startNexusModsSso({
      onAuthorizeUrl: (url) => {
        setAuthorizeUrl(url);
        setStep(1);
      },
      onApiKey: async (apiKey) => {
        setStep(3);
        try {
          const profile = await loginWithApiKey(apiKey);
          onDone(profile);
        } catch (e) {
          if (e instanceof NeedsRegistrationError) onNeedsRegistration(apiKey);
          else onError(signInErrorMessage(e, 'Failed to authorize.'));
        }
      },
      onError: (m) => onError(m),
    });
    handleRef.current = handle;
    return () => handle.cancel();
  }, [onDone, onNeedsRegistration, onError]);

  return (
    <div className="flex flex-col gap-4">
      <ol className="flex flex-col gap-1.5 text-[13px]">
        {SSO_STEPS.map((label, i) => (
          <li
            key={label}
            className={cn(
              'flex items-center gap-2',
              i === step ? 'font-medium text-tx1' : i < step ? 'text-ok' : 'text-tx4',
            )}
          >
            {i < step ? (
              <CircleCheck size={14} />
            ) : i === step ? (
              <CircleDot size={14} className="text-gold-tx" />
            ) : (
              <Circle size={14} />
            )}
            {label}
          </li>
        ))}
      </ol>
      {authorizeUrl && step <= 2 && (
        <button
          type="button"
          onClick={() => {
            window.open(authorizeUrl, '_blank');
            setStep(2);
          }}
          className="h-10 rounded-input bg-gold px-4 text-[14px] font-medium text-gold-on"
        >
          Open Nexus Mods Site
        </button>
      )}
      {step === 2 && (
        <p className="text-[13px] text-tx3">
          Click the yellow &lsquo;Authorise&rsquo; button on Nexus Mods.
        </p>
      )}
      <button type="button" onClick={onCancel} className="text-[12px] text-tx4 hover:text-gold-tx">
        Cancel
      </button>
    </div>
  );
}

function ApiKeyFlow({
  onDone,
  onNeedsRegistration,
  onError,
  onCancel,
}: {
  onDone: (p: ProfileModel) => void;
  onNeedsRegistration: (apiKey: string) => void;
  onError: (m: string) => void;
  onCancel: () => void;
}) {
  const [apiKey, setApiKey] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    const key = apiKey.trim();
    if (!key || busy) return;
    setBusy(true);
    onError('');
    try {
      onDone(await loginWithApiKey(key));
    } catch (e) {
      if (e instanceof NeedsRegistrationError) onNeedsRegistration(key);
      else onError(signInErrorMessage(e, 'Invalid API key.'));
      setBusy(false);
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
      <label className="text-[13px] text-tx3" htmlFor="apikey">
        Nexus Mods API key
      </label>
      <input
        id="apikey"
        type="password"
        autoComplete="off"
        value={apiKey}
        onChange={(e) => setApiKey(e.target.value)}
        className="rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1"
        placeholder="Paste your API key"
      />
      <button
        type="submit"
        disabled={busy || !apiKey.trim()}
        className="h-10 rounded-input bg-gold px-4 text-[14px] font-medium text-gold-on disabled:opacity-60"
      >
        {busy ? 'Signing in…' : 'Sign in'}
      </button>
      <button type="button" onClick={onCancel} className="text-[12px] text-tx4 hover:text-gold-tx">
        Back
      </button>
    </form>
  );
}

// First-time NexusMods sign-in: collects an email (for alerts) before creating the account.
function RegisterFlow({
  apiKey,
  onDone,
  onError,
  onCancel,
}: {
  apiKey: string;
  onDone: (p: ProfileModel) => void;
  onError: (m: string) => void;
  onCancel: () => void;
}) {
  const [email, setEmail] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    if (busy) return;
    setBusy(true);
    onError('');
    try {
      onDone(await registerWithApiKey(apiKey, email.trim() || null));
    } catch (e) {
      onError(apiErrorMessage(e, 'Could not create your account.'));
      setBusy(false);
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
      <label className="text-[13px] text-tx3" htmlFor="register-email">
        Email <span className="text-tx4">(optional)</span>
      </label>
      <input
        id="register-email"
        type="email"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        className="rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1"
        placeholder="you@example.com"
      />
      <p className="text-[12px] text-tx4">
        Used for account alerts. Leave blank to use the email on your Nexus Mods account. You can
        change it later in your profile.
      </p>
      <button
        type="submit"
        disabled={busy}
        className="h-10 rounded-input bg-gold px-4 text-[14px] font-medium text-gold-on disabled:opacity-60"
      >
        {busy ? 'Creating account…' : 'Create account'}
      </button>
      <button type="button" onClick={onCancel} className="text-[12px] text-tx4 hover:text-gold-tx">
        Cancel
      </button>
    </form>
  );
}
