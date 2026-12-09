import { useEffect, useRef, useState } from 'react';
import { Link, useSearch } from '@tanstack/react-router';
import { appUserConfirmEmail } from '@/api/generated/app-user/app-user';
import { apiErrorMessage } from '@/api/http';
import { useAuth } from '@/lib/auth/AuthContext';

type Phase = { kind: 'working' } | { kind: 'success' } | { kind: 'error'; message: string };

export function ConfirmEmailScreen() {
  const { token } = useSearch({ from: '/confirm-email' });
  const { status, refreshProfile } = useAuth();
  const [phase, setPhase] = useState<Phase>(() =>
    token
      ? { kind: 'working' }
      : { kind: 'error', message: 'This confirmation link is missing its token.' },
  );
  const startedRef = useRef(false);

  useEffect(() => {
    // Wait for the session to settle: before that `status` is always 'loading', and the profile it loads would race
    // the confirmation.
    if (startedRef.current || status === 'loading') return;
    startedRef.current = true;

    if (!token) return;

    appUserConfirmEmail({ token })
      .then(async () => {
        // Refresh so the Profile screen shows the verified email without a manual reload.
        if (status === 'authenticated') await refreshProfile();
        setPhase({ kind: 'success' });
      })
      .catch((e: unknown) =>
        setPhase({ kind: 'error', message: apiErrorMessage(e, 'Could not confirm your email.') }),
      );
  }, [token, status, refreshProfile]);

  return (
    <div className="flex h-full items-center justify-center bg-bg p-4">
      <div className="w-[400px] rounded-panel border border-bd1 bg-sf p-6 text-center">
        <h1 className="mb-3 text-[16px] font-semibold text-tx1">Confirm your email</h1>

        {phase.kind === 'working' && <p className="text-[13px] text-tx3">Confirming your email…</p>}

        {phase.kind === 'success' && (
          <div>
            <p className="mb-4 text-[13px] text-tx2">Your email is confirmed. Thanks!</p>
            <Link to="/profile" className="text-[13px]">
              Go to Profile
            </Link>
          </div>
        )}

        {phase.kind === 'error' && (
          <div>
            <p className="mb-4 text-[13px] text-danger">{phase.message}</p>
            <Link to="/profile" className="text-[13px]">
              Back to Profile
            </Link>
          </div>
        )}
      </div>
    </div>
  );
}
