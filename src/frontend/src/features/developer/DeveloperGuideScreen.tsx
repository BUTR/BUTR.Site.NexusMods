import type { ReactNode } from 'react';
import { Link } from '@tanstack/react-router';
import { Card, CardBody } from '@/components/app/Card';

// Authored as TSX prose since the app has no markdown renderer.

function Section({ id, title, children }: { id: string; title: string; children: ReactNode }) {
  return (
    <section id={id} className="mt-8 scroll-mt-6">
      <h2 className="text-[16px] font-semibold text-tx1">{title}</h2>
      <div className="mt-2 flex flex-col gap-3 text-[14px] leading-relaxed text-tx2">
        {children}
      </div>
    </section>
  );
}

function Code({ children }: { children: ReactNode }) {
  return (
    <pre className="overflow-x-auto rounded-input border border-bd3 bg-hl px-3 py-2 text-[13px] leading-relaxed text-tx1">
      <code>{children}</code>
    </pre>
  );
}

function Inline({ children }: { children: ReactNode }) {
  return (
    <span className="rounded bg-hl px-1 py-0.5 font-mono text-[13px] text-tx1">{children}</span>
  );
}

const HMAC_SNIPPET = `import hashlib, hmac, time

def verify(secret: str, headers: dict, raw_body: bytes) -> bool:
    ts = headers["X-BUTR-Timestamp"]
    # Reject replays older than 5 minutes.
    if abs(time.time() - int(ts)) > 300:
        return False
    signed = f"{ts}.".encode() + raw_body
    expected = "sha256=" + hmac.new(secret.encode(), signed, hashlib.sha256).hexdigest()
    return hmac.compare_digest(expected, headers["X-BUTR-Signature-256"])`;

const POLL_RESPONSE = `{
  "events": [
    {
      "id": "0192f0a1-...-v7",
      "type": "crash_report.fingerprint.new",
      "tenant": 1,
      "occurredAt": "2026-07-18T22:00:00Z",
      "data": {
        "crashReportId": "…",
        "fingerprint": "8ZK3…",
        "gameVersion": "v1.2.9",
        "exceptionType": "System.NullReferenceException",
        "url": "https://report.butr.link/…"
      }
    }
  ],
  "nextCursor": "0192f0a1-...-v7"
}`;

export function DeveloperGuideScreen() {
  return (
    <div className="mx-auto max-w-[820px] px-6 py-8">
      <h1 className="text-[22px] font-semibold text-tx1">Developer Guide — Crash Triage Events</h1>
      <p className="mt-2 text-[14px] leading-relaxed text-tx2">
        Build automatic triage flows (a Claude instance, a bot, a script) that react to new crash
        reports and new crash fingerprints. The model is <strong>thin push + rich pull</strong>: you
        receive a small event, then pull full details from the REST API and write your verdict back.
        Every REST call below links to the live{' '}
        <Link to="/api" className="text-[#d9c98d] hover:underline">
          API reference
        </Link>
        .
      </p>

      <Card className="mt-6">
        <CardBody className="flex flex-col gap-2 text-[13px] text-tx2">
          <div className="font-medium text-tx1">Two event types</div>
          <div>
            <Inline>crash_report.created</Inline> — a new crash report was ingested (may share a
            fingerprint with earlier ones).
          </div>
          <div>
            <Inline>crash_report.fingerprint.new</Inline> — the first time a given crash signature
            is seen for a tenant: a brand-new issue.
          </div>
          <div className="text-tx3">
            Delivery is at-most-once and the same fingerprint can appear more than once — dedupe by
            fingerprint if you triage per signature.
          </div>
        </CardBody>
      </Card>

      <Section id="api-keys" title="1. Authentication — API keys">
        <p>
          Machine access uses a personal API key. Create one under your account (or{' '}
          <Inline>POST /api/v1/user/api-keys</Inline> with a session token). The raw key is shown{' '}
          <strong>once</strong> — store it securely. A key inherits your per-tenant roles and
          visibility, so it only sees crash reports involving your mods (staff see everything).
        </p>
        <p>Send two headers on every request:</p>
        <Code>{`X-Api-Key: butr_xxxxxxxxxxxx…
Tenant: 1        # 1 = Bannerlord`}</Code>
        <p className="text-tx3">
          Revoke a key any time with <Inline>DELETE /api/v1/user/api-keys/{'{id}'}</Inline>;
          revocation takes effect within a minute.
        </p>
      </Section>

      <Section id="polling" title="2. Polling (Tier 1)">
        <p>
          Poll{' '}
          <Inline>
            GET /api/v1/events?since={'{cursor}'}&limit={'{n}'}
          </Inline>{' '}
          for events after a cursor, oldest first. Omit <Inline>since</Inline> to start from the
          beginning. Persist the returned <Inline>nextCursor</Inline> and pass it back next time; an
          empty list means you are caught up.
        </p>
        <Code>{`curl -H "X-Api-Key: $KEY" -H "Tenant: 1" \\
  "https://sitenexusmods3.butr.link/api/v1/events?limit=50"`}</Code>
        <Code>{POLL_RESPONSE}</Code>
      </Section>

      <Section id="webhooks" title="3. Webhooks (Tier 2)">
        <p>
          Prefer push? Register a subscription with{' '}
          <Inline>POST /api/v1/webhook-subscriptions</Inline> (fields: <Inline>name</Inline>,{' '}
          <Inline>url</Inline>, optional <Inline>eventTypes</Inline> filter, optional{' '}
          <Inline>secret</Inline> — omit it and one is generated and returned once). We POST each
          matching event to your URL; the body is identical to a polling event. Manage subscriptions
          with <Inline>GET/PUT/DELETE</Inline>, and inspect recent attempts via{' '}
          <Inline>GET /api/v1/webhook-subscriptions/{'{id}'}/deliveries</Inline>.
        </p>
        <div className="font-medium text-tx1">Headers on every delivery</div>
        <Code>{`X-BUTR-Event:          crash_report.created
X-BUTR-Event-Id:       <event id — use to dedupe>
X-BUTR-Delivery:       <delivery id>
X-BUTR-Timestamp:      <unix seconds>
X-BUTR-Signature-256:  sha256=<hex HMAC-SHA256("{timestamp}.{body}", secret)>`}</Code>
        <div className="font-medium text-tx1">Verify the signature</div>
        <Code>{HMAC_SNIPPET}</Code>
        <p className="text-tx3">
          Retries use escalating backoff (1m, 5m, 15m, 1h, 3h, 6h, 12h, 24h). After the attempts are
          exhausted a delivery is marked dead; after too many consecutive failures the subscription
          is auto-disabled and you are notified. Re-enabling it (PUT with{' '}
          <Inline>enabled: true</Inline>) resets the failure streak. Endpoints must be public HTTPS
          — internal/loopback addresses are rejected.
        </p>
      </Section>

      <Section id="mcp" title="4. MCP server (Tier 3)">
        <p>
          Prefer a conversational agent? The site hosts a Model Context Protocol server over
          Streamable HTTP at <Inline>/mcp</Inline>. Point a client at it with your API key and
          tenant as headers:
        </p>
        <Code>{`claude mcp add --transport http butr \\
  https://sitenexusmods3.butr.link/mcp \\
  --header "X-Api-Key: $KEY" --header "Tenant: 1"`}</Code>
        <div className="font-medium text-tx1">Tools</div>
        <ul className="ml-4 list-disc">
          <li>
            <Inline>list_new_crash_reports</Inline> — events after a cursor (persist the returned
            cursor).
          </li>
          <li>
            <Inline>list_fingerprints</Inline> — fingerprint groups, optionally filtered by status.
          </li>
          <li>
            <Inline>get_fingerprint_summary</Inline> — one group's exception, top module, count,
            status.
          </li>
          <li>
            <Inline>get_fingerprint_breakdown</Inline> — what varies between a group's reports over
            all time: game versions, involved module versions with first and last seen, modules
            loaded in every report, messages and reports per week. Messages are in the player's
            language, so one crash can show several.
          </li>
          <li>
            <Inline>resolve_fingerprint</Inline> — set a group's triage status and comment.
          </li>
          <li>
            <Inline>search_crash_reports</Inline> — individual reports by module, game version,
            fingerprint or exception text. Pass <Inline>report_id</Inline> (a report.butr.link id or
            URL) to find a report's fingerprint group.
          </li>
          <li>
            <Inline>find_mods_for_module</Inline> — the mods that ship a module id, on every
            provider. <Inline>ByStaff</Inline> links are confirmed;{' '}
            <Inline>ByUnverifiedFileExposure</Inline> means a file of that mod contains the module,
            which can be a repack, so it is a candidate only.
          </li>
        </ul>
      </Section>

      <Section id="write-back" title="5. Writing back a verdict">
        <p>
          Record triage with <Inline>PATCH /api/v1/crash-reports/group-resolve</Inline> (fingerprint
          + status + optional comment). Statuses: <Inline>Unresolved</Inline>,{' '}
          <Inline>NotMyFault</Inline>, <Inline>Known</Inline>, <Inline>Duplicate</Inline>,{' '}
          <Inline>CannotReproduce</Inline>, <Inline>Fixed</Inline>. The status is shared per
          fingerprint group.
        </p>
      </Section>

      <Section id="example" title="6. Worked example — a triage bot">
        <p>The minimal loop, whichever transport you choose:</p>
        <ol className="ml-4 list-decimal">
          <li>Create an API key; store it and an empty cursor.</li>
          <li>
            Poll <Inline>/api/v1/events</Inline> (or receive a webhook / call{' '}
            <Inline>list_new_crash_reports</Inline>).
          </li>
          <li>
            For a <Inline>crash_report.fingerprint.new</Inline> event, read the fingerprint from{' '}
            <Inline>data</Inline>.
          </li>
          <li>
            Inspect it (<Inline>get_fingerprint_summary</Inline>, or the grouped REST endpoint).
          </li>
          <li>
            Decide, then <Inline>resolve_fingerprint</Inline> / <Inline>group-resolve</Inline> with
            your verdict.
          </li>
          <li>
            Save <Inline>nextCursor</Inline> and repeat.
          </li>
        </ol>
        <p className="text-tx3">
          A runnable reference consumer (polling + signature verification) lives at{' '}
          <Inline>docs/samples/triage-bot.py</Inline> in the repository.
        </p>
      </Section>
    </div>
  );
}
