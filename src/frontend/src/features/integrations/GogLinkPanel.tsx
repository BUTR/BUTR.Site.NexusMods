import { ExternalLink } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Button } from '@/components/app/Button';
import { getGogAuthUrl, completeGogLink, confirmAccountMerge } from './api';
import { apiErrorMessage } from '@/api/http';
import type { AccountMergeConflictModel } from '@/api/generated/model/accountMergeConflictModel';

/**
 * GOG's OAuth redirect never returns to this app, so the user pastes the URL it lands on.
 * A conflict returns a single-use merge ticket, so confirming does not require re-pasting.
 * The server does not yet return a conflict for GOG (it errors instead), so the merge branch is
 * unreachable until it does.
 */
export function GogLinkPanel({
  onLinked,
  onCancel,
}: {
  onLinked: () => void;
  onCancel: () => void;
}) {
  const [authUrl, setAuthUrl] = useState<string | null>(null);
  const [callbackUrl, setCallbackUrl] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [conflict, setConflict] = useState<AccountMergeConflictModel | null>(null);
  const [ticket, setTicket] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    getGogAuthUrl()
      .then((u) => {
        if (active) setAuthUrl(u);
      })
      .catch((e: unknown) => {
        if (active) setError(apiErrorMessage(e, 'Could not start GOG sign-in.'));
      });
    return () => {
      active = false;
    };
  }, []);

  const confirm = async () => {
    // With a ticket in hand the paste is already spent; redeem the ticket and finish.
    if (ticket) {
      setBusy(true);
      setError(null);
      try {
        await confirmAccountMerge(ticket);
        onLinked();
      } catch (e) {
        // The ticket is single-use, so a failed redemption drops it and returns to the paste step.
        setTicket(null);
        setConflict(null);
        setError(
          `${apiErrorMessage(e, 'Failed to merge the accounts.')} Log in to GOG again and paste the new URL.`,
        );
      } finally {
        setBusy(false);
      }
      return;
    }

    if (!callbackUrl.trim()) {
      setError('Paste the URL GOG redirected you to.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const outcome = await completeGogLink(callbackUrl);
      if (outcome.linked) {
        onLinked();
        return;
      }
      if (outcome.conflict) {
        setConflict(outcome.conflict);
        if (outcome.conflict.mergeTicket) {
          setTicket(outcome.conflict.mergeTicket);
          setError(
            'This GOG account belongs to another BUTR account. Confirm to merge it into this one.',
          );
        } else {
          setError(
            'This GOG account is already linked to another account and cannot be merged automatically.',
          );
        }
        return;
      }
      setError('Failed to link.');
    } catch (e) {
      // ApiError.message is only "API error 400"; apiErrorMessage surfaces the server's reason.
      setError(apiErrorMessage(e, 'Failed to link.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="border-t border-bd2 bg-bg px-4 py-3">
      <div className="text-[12px] text-tx3">
        GOG doesn&rsquo;t redirect back automatically. Log in, then paste the URL you land on.
      </div>

      <div className="mt-3">
        <Button
          disabled={!authUrl || busy}
          onClick={() => authUrl && window.open(authUrl, '_blank', 'noopener,noreferrer')}
        >
          Log in to GOG
          <ExternalLink size={14} />
        </Button>
      </div>

      <input
        value={callbackUrl}
        onChange={(e) => setCallbackUrl(e.target.value)}
        placeholder="https://embed.gog.com/on_login_success?...code=..."
        className="mt-3 w-full rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1"
      />

      {error && <p className="mt-2 text-[12px] text-danger">{error}</p>}

      {conflict?.canMerge && (
        <div className="mt-2 rounded-input border border-bd2 bg-sf px-3 py-2 text-[12px] text-tx3">
          The other account brings along: {conflict.integrations.join(', ') || 'none'}
          {Number(conflict.linkedListingCount) > 0 &&
            `, ${conflict.linkedListingCount} mod source${Number(conflict.linkedListingCount) === 1 ? '' : 's'}`}
        </div>
      )}

      <div className="mt-3 flex items-center gap-2">
        <Button variant="primary" disabled={busy} onClick={confirm}>
          {busy ? 'Linking…' : ticket ? 'Confirm merge' : 'Confirm'}
        </Button>
        <Button disabled={busy} onClick={onCancel}>
          Cancel
        </Button>
      </div>
    </div>
  );
}
