import {
  ArrowDown,
  ArrowUp,
  Check,
  Copy,
  ExternalLink,
  GitPullRequest,
  Search,
  X,
} from 'lucide-react';
import { useEffect, useId, useState } from 'react';
import type { CrashReportRow } from './types';
import { StatusBadge } from '@/components/app/Badge';
import { Button } from '@/components/app/Button';
import { STATUS_ORDER } from '@/components/app/badgeTokens';
import { apiErrorMessage } from '@/api/http';
import { useCrashReportUpdate } from './api';

const isTextEntry = (el: EventTarget | null) =>
  el instanceof HTMLElement && el.matches('input, textarea, select, [contenteditable="true"]');

export function PeekPanel({
  row,
  fpCount,
  onClose,
  onPrev,
  onNext,
  onFilterFp,
  onFilterModule,
}: {
  row: CrashReportRow;
  /** Null when the count is not loaded (the list is not pinned to this fingerprint). */
  fpCount: number | null;
  onClose: () => void;
  onPrev: () => void;
  onNext: () => void;
  onFilterFp: (fp: string) => void;
  onFilterModule: (module: string) => void;
}) {
  const [status, setStatus] = useState(row.status);
  const [comment, setComment] = useState(row.comment);
  const [copied, setCopied] = useState(false);
  const [submitted, setSubmitted] = useState<{ status: string; comment: string } | null>(null);
  const update = useCrashReportUpdate();
  const statusId = useId();
  const commentId = useId();

  // The server values the form was last synced to. A refetch hands over a new `row` object on
  // every poll, so the form resets only for another report or for changed values it has not edited.
  const [synced, setSynced] = useState({ id: row.id, status: row.status, comment: row.comment });
  const dirty = status !== synced.status || comment !== synced.comment;
  if (row.id !== synced.id) {
    setSynced({ id: row.id, status: row.status, comment: row.comment });
    setStatus(row.status);
    setComment(row.comment);
    setSubmitted(null);
    setCopied(false);
  } else if (row.status !== synced.status || row.comment !== synced.comment) {
    setSynced({ id: row.id, status: row.status, comment: row.comment });
    if (!dirty) {
      setStatus(row.status);
      setComment(row.comment);
    }
  }

  // Only the latest save of this report describes the form; edits after it make it stale.
  const mine = update.savingId === row.id;
  const matchesSubmitted =
    submitted !== null && submitted.status === status && submitted.comment === comment;
  const saving = mine && update.isPending;
  const queued = mine && update.isPaused;
  const saved = mine && update.isSuccess && matchesSubmitted;
  const failed = mine && update.error !== null && matchesSubmitted;

  const save = () => {
    setSubmitted({ status, comment });
    update.save(row.id, status, comment);
  };

  // Escape in a field leaves the field first, so a half-typed comment is not lost to one key.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || e.defaultPrevented) return;
      if (isTextEntry(e.target)) {
        (e.target as HTMLElement).blur();
        return;
      }
      onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  // "fixes fp:XXXX" in a merged GitHub PR auto-resolves the group.
  const copyFpReference = () => {
    void navigator.clipboard?.writeText(`fixes fp:${row.fp}`);
    setCopied(true);
  };

  return (
    <div className="flex min-h-0 flex-1 flex-col">
      <div className="flex shrink-0 items-center gap-2 border-b border-bd2 px-4 py-3">
        <span className="font-mono text-[13px] font-medium text-gold-tx">{row.id}</span>
        <StatusBadge status={row.status} />
        <div className="ml-auto flex items-center gap-0.5 text-tx3">
          <button
            type="button"
            onClick={onPrev}
            title="Previous"
            aria-label="Previous report"
            className="flex h-7 w-7 items-center justify-center rounded-input transition-colors hover:bg-hl hover:text-tx1"
          >
            <ArrowUp />
          </button>
          <button
            type="button"
            onClick={onNext}
            title="Next"
            aria-label="Next report"
            className="flex h-7 w-7 items-center justify-center rounded-input transition-colors hover:bg-hl hover:text-tx1"
          >
            <ArrowDown />
          </button>
          <button
            type="button"
            onClick={onClose}
            title="Close"
            aria-label="Close"
            className="flex h-7 w-7 items-center justify-center rounded-input transition-colors hover:bg-hl hover:text-tx1"
          >
            <X />
          </button>
        </div>
      </div>

      <div className="min-h-0 flex-1 overflow-y-auto px-4 py-3">
        <div className="break-words text-[14px] font-medium text-tx1">
          <bdi>{row.exception}</bdi>
        </div>

        <dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-2 text-[13px]">
          <Detail label="Game" value={row.game} mono />
          <Detail label="Report version" value={row.version || '—'} mono />
          <Detail label="Date (UTC)" value={row.date} mono />
          <Detail label="Runtime" value={row.runtime ?? '—'} mono />
        </dl>

        <div className="mt-3 rounded-input border border-bd1 bg-sf px-3 py-2">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => onFilterFp(row.fp)}
              title="Filter to this fingerprint"
              className="flex min-w-0 items-center gap-2 text-left hover:text-gold-tx"
            >
              <span className="truncate font-mono text-[13px] text-gold-tx">fp:{row.fp}</span>
              <StatusBadge status={row.fpStatus} />
            </button>
            <button
              type="button"
              onClick={copyFpReference}
              title='Copy a "fixes fp:…" reference to paste into a GitHub PR'
              className="ml-auto inline-flex shrink-0 items-center gap-1 text-[12px] text-tx3 transition-colors hover:text-tx1"
            >
              {copied ? <Check size={14} className="text-ok" /> : <Copy size={14} />}
              {copied ? 'Copied' : 'Copy fixes fp:'}
            </button>
          </div>
          {fpCount !== null && (
            <div className="mt-1 text-[12px] text-tx4">
              {fpCount === 1
                ? '1 report shares this fingerprint'
                : `${fpCount.toLocaleString()} reports share this fingerprint`}
            </div>
          )}
        </div>

        <div className="mt-3">
          <div className="mb-1 text-[12px] font-medium text-tx3">Involved modules</div>
          {row.involved.length === 0 ? (
            <div className="text-[13px] text-tx4">None recorded.</div>
          ) : (
            // Two sibling buttons: the id filters every version, the version pins one build; both
            // feed the same `module` filter.
            row.involved.map((m) => (
              <div key={m.id} className="flex items-baseline gap-1 text-[13px]">
                <button
                  type="button"
                  title={`Filter by ${m.id}`}
                  onClick={() => onFilterModule(m.id)}
                  className="inline-flex items-center gap-1 text-left text-gold-tx hover:underline"
                >
                  <Search size={12} className="text-tx4" />
                  {m.id}
                </button>
                {m.version && (
                  <button
                    type="button"
                    title={`Filter by ${m.id} at ${m.version}`}
                    onClick={() => onFilterModule(`${m.id}@${m.version}`)}
                    className="font-mono text-tx4 hover:text-gold-tx hover:underline"
                  >
                    {m.version}
                  </button>
                )}
              </div>
            ))
          )}
        </div>

        <pre className="mt-3 overflow-x-auto rounded-input bg-[#1e2126] p-3 font-mono text-[12px] leading-relaxed text-[#c6cbd2]">
          {row.message || 'No exception text.'}
        </pre>

        <div className="mt-3">
          <label htmlFor={statusId} className="mb-1 block text-[12px] font-medium text-tx3">
            Status
          </label>
          <select
            id={statusId}
            value={status}
            onChange={(e) => setStatus(e.target.value)}
            className="h-8 w-full rounded-input border border-bd3 bg-sf px-3 text-[13px] text-tx1"
          >
            {STATUS_ORDER.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
          {row.fixedIn && (
            <a
              href={`https://github.com/${row.fixedIn.split('#')[0]}/pull/${row.fixedIn.split('#')[1]}`}
              target="_blank"
              rel="noreferrer"
              className="mt-2 inline-flex items-center gap-1 rounded-pill bg-goldbg px-2 py-0.5 font-mono text-[12px]"
            >
              <GitPullRequest size={12} />
              Fixed in {row.fixedIn}
              <ExternalLink size={12} />
            </a>
          )}
        </div>

        <div className="mt-3">
          <label htmlFor={commentId} className="mb-1 block text-[12px] font-medium text-tx3">
            Comment
          </label>
          <textarea
            id={commentId}
            value={comment}
            onChange={(e) => setComment(e.target.value)}
            rows={3}
            className="w-full rounded-input border border-bd3 bg-sf px-3 py-2 text-[13px] text-tx1 outline-none focus:border-gold"
          />
        </div>
      </div>

      {(queued || failed) && (
        <div
          role="alert"
          className="shrink-0 border-t border-bd2 px-4 py-2 text-[12px] text-danger"
        >
          {queued
            ? 'You are offline. The change is not saved yet; it will be sent when you reconnect.'
            : apiErrorMessage(update.error, 'Could not save the report.')}
        </div>
      )}
      <div className="flex shrink-0 items-center gap-2 border-t border-bd2 px-4 py-3">
        <Button variant="primary" disabled={saving || queued} onClick={save}>
          {saved && <Check size={14} />}
          {saving ? 'Saving…' : queued ? 'Queued' : saved ? 'Saved' : 'Save'}
        </Button>
        {row.url && (
          <a
            href={row.url}
            target="_blank"
            rel="noreferrer"
            className="ml-auto inline-flex items-center gap-1 text-[13px]"
          >
            Open full report
            <ExternalLink size={14} />
          </a>
        )}
      </div>
    </div>
  );
}

function Detail({ label, value, mono }: { label: string; value: string; mono?: boolean }) {
  return (
    <div>
      <dt className="text-tx4">{label}</dt>
      <dd className={mono ? 'font-mono text-tx1' : 'text-tx1'}>{value}</dd>
    </div>
  );
}
