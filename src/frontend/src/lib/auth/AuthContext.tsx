import {
  createContext,
  use,
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import type { ProfileModel } from '@/api/generated/model';
import { appUserProfile } from '@/api/generated/app-user/app-user';
import { authenticationLogout } from '@/api/generated/authentication/authentication';
import { getToken, clearToken, isDemo, demoToken, demoRole, setToken } from './token';
import { config } from '@/lib/config';
import { setTokenRefreshedHandler, setUnauthorizedHandler, unwrap, ApiError } from '@/api/http';
import { roleForTenant, type RoleName, ROLES } from './roles';
import { makeDemoProfile } from './demoProfile';
import { getTenantId, setTenantId as persistTenantId } from '@/lib/tenant';
import { STORAGE_KEYS } from '@/lib/storage';

// 'unavailable': a token is held but unvalidated because the backend is unreachable. The session is
// presumed intact and validation retries rather than signing out.
type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'unavailable';

interface AuthContextValue {
  status: AuthStatus;
  profile: ProfileModel | null;
  tenantId: number;
  role: RoleName;
  isDemo: boolean;
  setTenantId: (id: number) => void;
  applyProfile: (profile: ProfileModel) => void;
  refreshProfile: () => Promise<void>;
  demoLogin: (role?: RoleName) => void;
  logout: () => void;
  // Re-attempt token validation after a backend outage (status === 'unavailable').
  retry: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [status, setStatus] = useState<AuthStatus>('loading');
  const [profile, setProfile] = useState<ProfileModel | null>(null);
  const [tenantId, setTenantIdState] = useState<number>(getTenantId());
  const [demo, setDemo] = useState(false);
  // Bumped by retry()/reconnect to re-run the bootstrap effect after an outage.
  const [bootstrapNonce, setBootstrapNonce] = useState(0);

  const retry = useCallback(() => setBootstrapNonce((n) => n + 1), []);

  const endSession = useCallback(() => {
    clearToken();
    setProfile(null);
    setDemo(false);
    setStatus('anonymous');
    queryClient.clear();
  }, [queryClient]);

  const logout = useCallback(() => {
    // Clearing storage alone leaves a copied token valid until it expires. apiFetch attaches the token
    // before its first await, so the request still carries it after endSession clears storage.
    const token = getToken();
    if (token && !isDemo(token)) void authenticationLogout({ keepalive: true }).catch(() => {});
    endSession();
    void navigate({ to: '/login' });
  }, [endSession, navigate]);

  // A 401 drops the session without leaving the page: the `_app` guard sends protected pages to
  // login, and anonymous ones (localization, confirm-email) stay usable.
  useEffect(() => {
    setUnauthorizedHandler(endSession);
  }, [endSession]);

  // Hydrate from a stored token on first load (and again on retry()/reconnect).
  useEffect(() => {
    const token = getToken();
    if (!token) {
      // eslint-disable-next-line react-hooks/set-state-in-effect -- hydration re-runs on retry()/reconnect
      setStatus('anonymous');
      return;
    }
    if (isDemo(token)) {
      // Rebuild at the role the stored token names, so a demo staff session survives a reload.
      setProfile(makeDemoProfile(demoRole(token)));
      setDemo(true);
      setStatus('authenticated');
      return;
    }
    if (token.type === 'demo') {
      // A demo session left over from a build that offered the demo.
      clearToken();
      setStatus('anonymous');
      return;
    }

    let cancelled = false;
    let attempt = 0;
    let timer: ReturnType<typeof setTimeout> | undefined;

    const load = async () => {
      try {
        const res = await appUserProfile();
        if (cancelled) return;
        const value = unwrap<ProfileModel | null>(res);
        if (value) {
          setProfile(value);
          setDemo(false);
          setStatus('authenticated');
        } else {
          setStatus('anonymous');
        }
      } catch (e) {
        if (cancelled) return;
        // Only a 401 invalidates the token; any other failure (5xx, network) keeps the session and
        // retries with backoff.
        if (e instanceof ApiError && e.status === 401) {
          setStatus('anonymous');
          return;
        }
        setStatus('unavailable');
        attempt += 1;
        const delay = Math.min(30_000, 1_000 * 2 ** Math.min(attempt, 5));
        timer = setTimeout(() => void load(), delay);
      }
    };

    void load();

    // Recover immediately when connectivity returns instead of waiting out the backoff.
    const onOnline = () => {
      attempt = 0;
      if (timer) clearTimeout(timer);
      void load();
    };
    window.addEventListener('online', onOnline);

    return () => {
      cancelled = true;
      if (timer) clearTimeout(timer);
      window.removeEventListener('online', onOnline);
    };
  }, [bootstrapNonce]);

  const setTenantId = useCallback(
    (id: number) => {
      persistTenantId(id);
      setTenantIdState(id);
      // Query keys do not carry the tenant: reset rather than invalidate, so the previous tenant's
      // rows are never shown, or acted on, while the new ones load.
      void queryClient.resetQueries();
    },
    [queryClient],
  );

  const applyProfile = useCallback((next: ProfileModel) => {
    setProfile(next);
    setDemo(false);
    setStatus('authenticated');
  }, []);

  // Re-reads the profile from the backend.
  const refreshProfile = useCallback(async () => {
    if (isDemo(getToken())) return;
    const value = unwrap<ProfileModel | null>(await appUserProfile());
    if (value) setProfile(value);
  }, []);

  // A re-minted token means roles or integrations changed; the profile drives the role-gated UI.
  useEffect(() => {
    let inFlight = false;
    setTokenRefreshedHandler(() => {
      if (inFlight) return;
      inFlight = true;
      refreshProfile()
        .catch(() => {})
        .finally(() => {
          inFlight = false;
        });
    });
  }, [refreshProfile]);

  // Another tab signing out, signing in or re-minting the token writes the shared `token` key.
  const userId = profile?.userId ?? null;
  useEffect(() => {
    const onStorage = (e: StorageEvent) => {
      if (e.storageArea !== localStorage || (e.key !== STORAGE_KEYS.token && e.key !== null))
        return;
      const token = getToken();
      if (!token) {
        if (status === 'authenticated' || status === 'unavailable') endSession();
        return;
      }
      if (status !== 'authenticated' || isDemo(token) !== demo) {
        queryClient.clear();
        retry();
        return;
      }
      if (demo) return;
      // A re-minted token for the same user only needs fresh claims; another user's needs a reset.
      void appUserProfile()
        .then((res) => {
          const value = unwrap<ProfileModel | null>(res);
          if (!value) return;
          if (value.userId !== userId) queryClient.clear();
          setProfile(value);
          setDemo(false);
        })
        .catch(() => {});
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, [status, demo, userId, endSession, retry, queryClient]);

  // Picks up changes made elsewhere (an email confirmed in another tab) when the user comes back.
  useEffect(() => {
    if (status !== 'authenticated') return;
    let last = Date.now();
    const onFocus = () => {
      if (document.visibilityState === 'hidden' || Date.now() - last < 5_000) return;
      last = Date.now();
      refreshProfile().catch(() => {});
    };
    window.addEventListener('focus', onFocus);
    document.addEventListener('visibilitychange', onFocus);
    return () => {
      window.removeEventListener('focus', onFocus);
      document.removeEventListener('visibilitychange', onFocus);
    };
  }, [status, refreshProfile]);

  const demoLogin = useCallback((role: RoleName = ROLES.user) => {
    if (!config.demoEnabled) return;
    setToken(demoToken(role));
    setProfile(makeDemoProfile(role));
    setDemo(true);
    setStatus('authenticated');
  }, []);

  const role = useMemo(() => roleForTenant(profile, tenantId), [profile, tenantId]);

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      profile,
      tenantId,
      role,
      isDemo: demo,
      setTenantId,
      applyProfile,
      refreshProfile,
      demoLogin,
      logout,
      retry,
    }),
    [
      status,
      profile,
      tenantId,
      role,
      demo,
      setTenantId,
      applyProfile,
      refreshProfile,
      demoLogin,
      logout,
      retry,
    ],
  );

  return <AuthContext value={value}>{children}</AuthContext>;
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const ctx = use(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}
