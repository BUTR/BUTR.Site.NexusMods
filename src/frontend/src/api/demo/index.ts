// Demo-mode request resolver. api/http.ts routes every request here when the session token is the
// demo token; responses are backend-shaped `{ value, error }` envelopes.

import {
  seedReports,
  MODULE_IDS,
  MODULE_VERSION_VALUES,
  EXCEPTION_TYPES,
  GAME_VERSIONS,
  MOD_NAMES,
  MODULES_BY_MOD_PAIR,
  type DemoReport,
} from './data';
import { sortGameVersions } from '@/features/crashReports/logic';
import {
  directoryUsers,
  quartzExecutionLog,
  quartzRunOutput,
  DEMO_RUNNING_RUN,
  seedManualLinks,
  seedQuartzJobs,
  seedRoleGrants,
  detachPreview,
  listingProviderFor,
  distributedByOthers,
  exposedMods,
  mergeTargetsFor,
  modReleases,
  seedApiKeys,
  seedIntegrations,
  seedMods,
  seedNotificationPrefs,
  seedWebhooks,
  webhookDeliveries,
  daysAgoIso,
} from './userData';

// In-memory session state; mutations persist until reload.
let reports: DemoReport[] = seedReports();
let mods = seedMods(reports);
let apiKeys = seedApiKeys();
let webhooks = seedWebhooks();
let notificationPrefs = seedNotificationPrefs();
// Detaching releases listings but never unlinks the identity, so this is never reassigned.
const integrations = seedIntegrations();
let manualLinks = seedManualLinks();
let quartzJobs = seedQuartzJobs();
let roleGrants = seedRoleGrants();
let idSeq = 1;
// `-new-` keeps generated ids clear of the seeded `demo-key-1`, `demo-mod-1`, ...
const nextId = (prefix: string) => `${prefix}-new-${idSeq++}`;
let views: Array<{
  viewId: string;
  name: string;
  payload: string;
  createdAt: string;
  updatedAt: string;
}> = [];
let viewSeq = 1;

type Envelope = { value: unknown; error: null };
const ok = (value: unknown): Envelope => ({ value, error: null });

const OPS = [
  '@=*',
  '==*',
  '_=*',
  '!@=',
  '>=',
  '<=',
  '!=',
  '@=',
  '_=',
  '=_',
  '==',
  '>',
  '<',
] as const;
interface Term {
  name: string;
  op: string;
  value: string;
}
function parseTerms(filters: string | null): Term[] {
  if (!filters) return [];
  return filters
    .split(/(?<!\\),/)
    .map((raw) => raw.replace(/\\,/g, ','))
    .flatMap((part) => {
      for (const op of OPS) {
        const i = part.indexOf(op);
        if (i > 0) return [{ name: part.slice(0, i), op, value: part.slice(i + op.length) }];
      }
      return [];
    });
}

/** Unified module filter: "id@version" pins a version, a bare "id" matches any version. */
function matchesModule(r: DemoReport, value: string): boolean {
  return value.includes('@')
    ? r.moduleIdToVersion.some((m) => `${m.moduleId}@${m.version}` === value)
    : r.involvedModuleIds.includes(value);
}

function matchesTerm(r: DemoReport, t: Term): boolean {
  const ci = (a: string, b: string) => a.toLowerCase().includes(b.toLowerCase());
  switch (t.name) {
    case 'Status':
      return r.status.toLowerCase() === t.value.toLowerCase();
    // Group-level resolution, distinct from the report's own `Status`.
    case 'FingerprintStatus':
      return r.fingerprintStatus.toLowerCase() === t.value.toLowerCase();
    // Resolved through the modules the listing ships, as the backend does.
    case 'ModPairs':
      return (MODULES_BY_MOD_PAIR[t.value] ?? []).some((id) => r.involvedModuleIds.includes(id));
    case 'Fingerprint':
      return r.fingerprint === t.value;
    case 'GameVersion':
      return r.gameVersion === t.value;
    // Exact match; the free-text `Exception` term also scans the body.
    case 'ExceptionType':
      return r.exceptionType === t.value;
    case 'Module':
      return matchesModule(r, t.value);
    case 'InvolvedModuleIds':
      return r.involvedModuleIds.includes(t.value);
    case 'ModuleVersions':
      return r.moduleIdToVersion.some((m) => m.version === t.value);
    case 'ModuleVersionPairs':
      return r.moduleIdToVersion.some((m) => `${m.moduleId}@${m.version}` === t.value);
    case 'Exception':
      return ci(r.exceptionType, t.value) || ci(r.exception, t.value);
    case 'CreatedAt':
      return t.op.startsWith('>') ? r.createdAt >= t.value : r.createdAt <= t.value;
    default:
      return true; // unknown filters are ignored in demo
  }
}

function applyFilters(list: DemoReport[], filters: string | null): DemoReport[] {
  const terms = parseTerms(filters);
  return terms.length === 0 ? list : list.filter((r) => terms.every((t) => matchesTerm(r, t)));
}

function sortReports(list: DemoReport[], sorts: string | null): DemoReport[] {
  if (!sorts) return list;
  const desc = sorts.startsWith('-');
  const key = desc ? sorts.slice(1) : sorts;
  // Must cover every key the list's columns declare as sortable.
  const pick: Record<string, (r: DemoReport) => string> = {
    CreatedAt: (r) => r.createdAt,
    ExceptionType: (r) => r.exceptionType,
    TopModule: (r) => r.topModule,
    Url: (r) => r.url,
    GameVersion: (r) => r.gameVersion,
    Status: (r) => r.status,
    FingerprintStatus: (r) => r.fingerprintStatus,
  };
  const get = pick[key];
  if (!get) return list;
  return [...list].sort(
    (a, b) => (get(a) < get(b) ? -1 : get(a) > get(b) ? 1 : 0) * (desc ? -1 : 1),
  );
}

function paginate<T>(list: T[], page: number, pageSize: number) {
  const totalCount = list.length;
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));
  const current = Math.min(Math.max(1, page), totalPages);
  const items = list.slice((current - 1) * pageSize, current * pageSize);
  return {
    items,
    metadata: { currentPage: current, totalPages, pageSize, totalCount },
  };
}

// Aggregates (`count`, `latest`) stay group-wide rather than recomputed over matching members, as
// the backend's per-fingerprint rollup does. Only terms `buildGroupedSieve` emits need a case.
function matchesGroupTerm(g: DemoGroup, members: DemoReport[], t: Term): boolean {
  switch (t.name) {
    case 'Fingerprint':
      return g.fingerprint === t.value;
    case 'ExceptionType':
      return g.exceptionType === t.value;
    case 'Status':
      return g.status.toLowerCase() === t.value.toLowerCase();
    case 'GameVersion':
      return g.gameVersions.includes(t.value);
    case 'Module':
      return members.some((r) => matchesModule(r, t.value));
    case 'Latest':
      return t.op.startsWith('>') ? g.latest >= t.value : g.latest <= t.value;
    default:
      return true; // unknown filters are ignored in demo
  }
}

interface DemoGroup {
  fingerprint: string;
  exceptionType: string;
  topModule: string;
  // Non-nullable, as CrashReportGroupModel declares it.
  topModuleVersion: string;
  gameVersions: string[];
  count: number;
  latest: string;
  status: string;
}

function grouped(filters: string | null, sorts: string | null) {
  const byFp = new Map<string, DemoReport[]>();
  for (const r of reports) {
    const arr = byFp.get(r.fingerprint);
    if (arr) arr.push(r);
    else byFp.set(r.fingerprint, [r]);
  }
  const terms = parseTerms(filters);
  let groups = [...byFp.values()]
    .map((rs) => ({
      members: rs,
      group: {
        fingerprint: rs[0].fingerprint,
        exceptionType: rs[0].exceptionType,
        topModule: rs[0].topModule,
        topModuleVersion:
          rs[0].moduleIdToVersion.find((m) => m.moduleId === rs[0].topModule)?.version ?? '',
        // Numeric version order (v1.2.9 before v1.2.11), as the backend's NaturalStringComparer.
        gameVersions: sortGameVersions([...new Set(rs.map((r) => r.gameVersion))]),
        count: rs.length,
        latest: rs.reduce((m, r) => (r.createdAt > m ? r.createdAt : m), rs[0].createdAt),
        // Read from the shared group field so this view and the list agree.
        status: rs[0].fingerprintStatus,
      } satisfies DemoGroup,
    }))
    .filter(({ group, members }) => terms.every((t) => matchesGroupTerm(group, members, t)))
    .map(({ group }) => group);
  if (sorts) {
    const desc = sorts.startsWith('-');
    const key = desc ? sorts.slice(1) : sorts;
    const pick: Record<string, (g: DemoGroup) => string | number> = {
      Latest: (g) => g.latest,
      Count: (g) => g.count,
      ExceptionType: (g) => g.exceptionType,
      TopModule: (g) => g.topModule,
      Status: (g) => g.status,
    };
    const get = pick[key];
    if (get)
      groups = [...groups].sort(
        (a, b) => (get(a) < get(b) ? -1 : get(a) > get(b) ? 1 : 0) * (desc ? -1 : 1),
      );
  }
  return groups;
}

function topExceptions(days: string | null) {
  // Absent `days` means all time. The client omits it rather than sending null; the backend's int?
  // binder rejects the literal string "null".
  const cutoff = days == null || days === '' || days === 'null' ? null : daysAgoIso(Number(days));
  const inRange = cutoff ? reports.filter((r) => r.createdAt >= cutoff) : reports;
  const counts = new Map<string, number>();
  for (const r of inRange) counts.set(r.exceptionType, (counts.get(r.exceptionType) ?? 0) + 1);
  const total = inRange.length;
  return {
    total,
    items: [...counts]
      .sort((a, b) => b[1] - a[1] || (a[0] < b[0] ? -1 : 1))
      .map(([type, count]) => ({
        type,
        count,
        // Percentage (0..100), as the backend sends it.
        percentage: total === 0 ? 0 : (count / total) * 100,
      })),
  };
}

// Stability per game version, module and module version: the share of reports not unresolved, as a
// 0..1 Score.
function involvedModules(gameVersions: string[], moduleIds: string[]) {
  const wantGame = new Set(gameVersions);
  const wantModule = new Set(moduleIds);
  const byGame = new Map<string, Map<string, Map<string, { stable: number; unstable: number }>>>();

  for (const r of reports) {
    if (wantGame.size > 0 && !wantGame.has(r.gameVersion)) continue;
    for (const { moduleId, version } of r.moduleIdToVersion) {
      if (wantModule.size > 0 && !wantModule.has(moduleId)) continue;
      const modules = byGame.get(r.gameVersion) ?? new Map();
      byGame.set(r.gameVersion, modules);
      const versions = modules.get(moduleId) ?? new Map();
      modules.set(moduleId, versions);
      const tally = versions.get(version) ?? { stable: 0, unstable: 0 };
      versions.set(version, tally);
      if (r.status.toLowerCase() === 'unresolved' || r.status.toLowerCase() === 'new')
        tally.unstable += 1;
      else tally.stable += 1;
    }
  }

  return [...byGame]
    .sort((a, b) => (a[0] < b[0] ? -1 : 1))
    .map(([gameVersion, modules]) => ({
      gameVersion,
      modules: [...modules].map(([moduleId, versions]) => ({
        moduleId,
        versions: [...versions].map(([version, t]) => {
          const seen = t.stable + t.unstable;
          const score = seen === 0 ? 0 : t.stable / seen;
          return {
            version,
            scores: [
              {
                version,
                score,
                value: seen,
                countStable: t.stable,
                countUnstable: t.unstable,
              },
            ],
            meanScore: score,
          };
        }),
      })),
    }));
}

/** One row per (date, game version, module), matching the backend's per-day/per-month shape. */
function crashReportsPerDate(q: URLSearchParams, grain: 'day' | 'month') {
  const from = q.get('from') ?? '';
  const to = q.get('to') ?? '';
  const moduleIds = new Set(q.getAll('module-ids').filter(Boolean));
  const gameVersions = new Set(q.getAll('game-versions').filter(Boolean));
  const modIds = q.getAll('mod-ids').filter(Boolean);

  const rows = new Map<
    string,
    {
      date: string;
      gameVersion: string;
      modId: string;
      moduleId: string;
      moduleVersion: string;
      count: number;
    }
  >();
  for (const r of reports) {
    const day = r.createdAt.slice(0, 10);
    if (from && day < from) continue;
    if (to && day > to) continue;
    if (gameVersions.size > 0 && !gameVersions.has(r.gameVersion)) continue;
    const date = grain === 'day' ? day : `${day.slice(0, 7)}-01`;
    for (const { moduleId, version } of r.moduleIdToVersion) {
      if (moduleIds.size > 0 && !moduleIds.has(moduleId)) continue;
      // No mod linkage in demo; echo the requested mod id.
      const modId = modIds[0] ?? '';
      const key = `${date}|${r.gameVersion}|${modId}|${moduleId}|${version}`;
      const row = rows.get(key) ?? {
        date,
        gameVersion: r.gameVersion,
        modId,
        moduleId,
        moduleVersion: version,
        count: 0,
      };
      row.count += 1;
      rows.set(key, row);
    }
  }
  return [...rows.values()].sort((a, b) => (a.date < b.date ? -1 : a.date > b.date ? 1 : 0));
}

function stats() {
  const now = Date.now();
  const within = (iso: string, days: number) => now - new Date(iso).getTime() <= days * 86_400_000;
  return {
    newThisWeek: reports.filter((r) => r.status === 'New' && within(r.createdAt, 7)).length,
    awaitingTriage: reports.filter((r) => r.status === 'New').length,
    fixed30d: reports.filter((r) => r.status === 'Fixed' && within(r.createdAt, 30)).length,
  };
}

// Mirrors AutocompleteService.AutocompleteByKeyAsync, including the 2-character minimum.
const AUTOCOMPLETE_TAKE = 10;

function suggest(pool: string[], q: string | null, take = AUTOCOMPLETE_TAKE): string[] {
  const s = (q ?? '').trim().toLowerCase();
  if (s.length < 2) return [];
  return pool
    .filter((v) => v.toLowerCase().includes(s))
    .sort()
    .slice(0, take);
}

// Mirrors GetModuleVersionsQueryHandler, which takes 25.
const SCOPED_VERSION_TAKE = 25;

function suggestModuleVersions(versionQuery: string | null, moduleId: string | null): string[] {
  if (!moduleId) return suggest(MODULE_VERSION_VALUES, versionQuery);
  const prefix = `${moduleId}@`;
  const pairs = [
    ...new Set(
      reports.flatMap((r) => r.moduleIdToVersion.map((m) => `${m.moduleId}@${m.version}`)),
    ),
  ];
  return (
    suggest(pairs, prefix + (versionQuery ?? ''), SCOPED_VERSION_TAKE)
      // `suggest` matches substrings, so re-check the prefix.
      .filter((x) => x.toLowerCase().startsWith(prefix.toLowerCase()))
      .map((x) => x.slice(prefix.length))
  );
}

export function resolveDemoRequest(path: string, init: RequestInit): Envelope {
  const url = new URL(path, 'http://demo');
  const p = url.pathname;
  const q = url.searchParams;
  const method = (init.method ?? 'GET').toUpperCase();
  const body = typeof init.body === 'string' ? safeParse(init.body) : undefined;
  const page = Number(q.get('page') ?? 1);
  const pageSize = Number(q.get('page-size') ?? 25);

  if (p === '/api/v1/crash-reports/paginated') {
    const filtered = sortReports(applyFilters(reports, q.get('filters')), q.get('sorts'));
    return ok(paginate(filtered, page, pageSize));
  }
  if (p === '/api/v1/crash-reports/grouped') {
    return ok(paginate(grouped(q.get('filters'), q.get('sorts')), page, pageSize));
  }
  if (p === '/api/v1/crash-reports/stats') return ok(stats());
  if (p === '/api/v1/crash-reports/Views') {
    if (method === 'POST') {
      const v = {
        viewId: `demo-view-${viewSeq++}`,
        name: String(body?.name ?? 'View'),
        payload: String(body?.payload ?? '{}'),
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
      };
      views = [...views, v];
      return ok(v);
    }
    return ok(views);
  }
  if (p.startsWith('/api/v1/crash-reports/Views/')) {
    if (method === 'DELETE') {
      const id = decodeURIComponent(p.split('/').pop() ?? '');
      views = views.filter((v) => v.viewId !== id);
    }
    return ok(true);
  }
  if (p === '/api/v1/crash-reports' && method === 'PATCH') {
    setStatus([String(body?.crashReportId)], body?.status, body?.comment);
    return ok(true);
  }
  if (p === '/api/v1/crash-reports/group-resolve' && method === 'PATCH') {
    // Only the fingerprint status changes; the report's own `status` is a separate column.
    setFingerprintStatus(String(body?.fingerprint), body?.status);
    return ok(true);
  }

  if (p === '/api/v1/user/mods/paginated') return ok(paginate(mods, page, pageSize));
  if (p === '/api/v1/user/mods/distributed-by-others')
    return ok(paginate(distributedByOthers(), page, pageSize));
  if (p === '/api/v1/mod-to-module/exposed-paginated')
    return ok(paginate(exposedMods(mods), page, pageSize));
  if (p === '/api/v1/mods/releases') return ok(modReleases(q.get('module-id') ?? ''));

  if (p.startsWith('/api/v1/user/mods/')) {
    const rest = p.slice('/api/v1/user/mods/'.length).split('/').map(decodeURIComponent);
    const byId = (id: string) => mods.find((m) => m.modId === id);

    if (rest[1] === 'merge-targets') return ok(mergeTargetsFor(mods, rest[0]));
    if (rest[1] === 'rename' && method === 'POST') {
      const mod = byId(rest[0]);
      if (mod)
        mods = mods.map((m) => (m === mod ? { ...m, name: String(body?.name ?? m.name) } : m));
      return ok(true);
    }
    if (rest[1] === 'merge' && method === 'POST') {
      // Everything the source owned moves to the target and the source is removed.
      const source = byId(rest[0]);
      const target = byId(rest[2]);
      if (source && target) {
        mods = mods
          .map((m) =>
            m === target
              ? {
                  ...m,
                  sources: [...m.sources, ...source.sources],
                  modules: [...m.modules, ...source.modules],
                  reports: m.reports + source.reports,
                }
              : m,
          )
          .filter((m) => m !== source);
      }
      return ok(true);
    }
    if (rest[1] === 'split' && method === 'POST') {
      // The listing leaves this mod and becomes one of its own.
      const mod = byId(rest[0]);
      const source = mod?.sources.find((s) => s.provider === rest[2] && s.id === rest[3]);
      if (mod && source) {
        mods = [
          ...mods.map((m) =>
            m === mod ? { ...m, sources: m.sources.filter((s) => s !== source) } : m,
          ),
          {
            key: nextId('demo-mod'),
            modId: nextId('demo-modid'),
            name: source.name,
            sources: [source],
            modules: [],
            sharedWith: [],
            reports: 0,
          },
        ];
      }
      return ok(true);
    }
    if (rest[1] === 'sources') {
      const mod = byId(rest[0]);
      if (mod && method === 'POST') {
        mods = mods.map((m) =>
          m === mod
            ? {
                ...m,
                sources: [
                  ...m.sources,
                  { provider: rest[2], id: rest[3], name: m.name, linkType: 'ByAPIConfirmation' },
                ],
              }
            : m,
        );
      }
      if (mod && method === 'DELETE') {
        mods = mods.map((m) =>
          m === mod
            ? {
                ...m,
                sources: m.sources.filter((s) => !(s.provider === rest[2] && s.id === rest[3])),
              }
            : m,
        );
      }
      return ok(true);
    }
    if (rest[0] === 'import' && method === 'POST') {
      // The seeded listings are already linked, so nothing imports.
      return ok(0);
    }
    if (rest.length === 2 && method === 'POST') {
      // POST /user/mods/{provider}/{id}: link a listing as a new mod.
      mods = [
        ...mods,
        {
          key: nextId('demo-mod'),
          modId: nextId('demo-modid'),
          name: `Listing ${rest[1]}`,
          sources: [
            {
              provider: rest[0],
              id: rest[1],
              name: `Listing ${rest[1]}`,
              linkType: 'ByAPIConfirmation',
            },
          ],
          modules: [],
          sharedWith: [],
          reports: 0,
        },
      ];
      return ok(true);
    }
    if (rest.length === 1 && method === 'DELETE') {
      mods = mods.filter((m) => m.modId !== rest[0]);
      return ok(true);
    }
  }

  if (p === '/api/v1/user/api-keys') {
    if (method === 'POST') {
      const name = String(body?.name ?? 'API key');
      const id = nextId('demo-key');
      const prefix = `butr_${id.replace(/[^a-z0-9]/gi, '').slice(-8)}`;
      apiKeys = [
        ...apiKeys,
        {
          id,
          name,
          keyPrefix: prefix,
          createdAt: new Date().toISOString(),
          lastUsedAt: null,
          revokedAt: null,
        },
      ];
      // The full secret is only returned on creation.
      return ok({
        id,
        name,
        key: `${prefix}_${'x'.repeat(24)}`,
        createdAt: new Date().toISOString(),
      });
    }
    return ok(apiKeys);
  }
  if (p.startsWith('/api/v1/user/api-keys/') && method === 'DELETE') {
    const id = decodeURIComponent(p.split('/').pop() ?? '');
    apiKeys = apiKeys.filter((k) => k.id !== id);
    return ok(true);
  }

  if (p === '/api/v1/webhook-subscriptions') {
    if (method === 'POST') {
      const sub = {
        subscriptionId: nextId('demo-hook'),
        name: String(body?.name ?? 'Webhook'),
        url: String(body?.url ?? ''),
        eventTypes: (body?.eventTypes as string[]) ?? [],
        enabled: true,
        consecutiveFailures: 0,
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
      };
      webhooks = [...webhooks, sub];
      return ok({ ...sub, secret: `whsec_${'y'.repeat(28)}` });
    }
    return ok(webhooks);
  }
  if (p.startsWith('/api/v1/webhook-subscriptions/')) {
    const rest = p
      .slice('/api/v1/webhook-subscriptions/'.length)
      .split('/')
      .map(decodeURIComponent);
    const id = rest[0];
    if (rest[1] === 'deliveries') return ok(webhookDeliveries(id));
    if (method === 'DELETE') {
      webhooks = webhooks.filter((w) => w.subscriptionId !== id);
      return ok(true);
    }
    if (method === 'PUT') {
      webhooks = webhooks.map((w) =>
        w.subscriptionId === id
          ? {
              ...w,
              name: body?.name == null ? w.name : String(body.name),
              url: body?.url == null ? w.url : String(body.url),
              eventTypes: (body?.eventTypes as string[]) ?? w.eventTypes,
              enabled: body?.enabled == null ? w.enabled : Boolean(body.enabled),
              // Re-enabling clears the failure streak, as the server does.
              consecutiveFailures: body?.enabled === true ? 0 : w.consecutiveFailures,
              updatedAt: new Date().toISOString(),
            }
          : w,
      );
      return ok(true);
    }
  }

  if (p === '/api/v1/user/notifications/preferences') {
    if (method === 'PUT') {
      notificationPrefs = {
        ...notificationPrefs,
        preferences:
          (body?.preferences as typeof notificationPrefs.preferences) ??
          notificationPrefs.preferences,
        discordMode:
          body?.discordMode == null ? notificationPrefs.discordMode : String(body.discordMode),
        discordWebhookUrl: body?.discordWebhookUrl == null ? null : String(body.discordWebhookUrl),
      };
      return ok(true);
    }
    return ok(notificationPrefs);
  }

  if (p === '/api/v1/user/integrations') return ok(integrations);
  if (p.startsWith('/api/v1/user/integrations/')) {
    const rest = p.slice('/api/v1/user/integrations/'.length).split('/').map(decodeURIComponent);
    const [type, action] = rest;
    if (action === 'detach-preview') return ok(detachPreview(mods, type));
    // Removing also drops roles granted via that identity; the demo seeds none.
    if (action === 'remove-preview') return ok({ listings: detachPreview(mods, type), roles: [] });
    if (action === 'detach' && method === 'POST') {
      // Identity-only providers (Discord, GOG) own no listings, so nothing is released.
      const provider = listingProviderFor(type);
      if (provider) {
        mods = mods.map((m) => ({
          ...m,
          sources: m.sources.filter((s) => s.provider !== provider),
        }));
      }
      return ok(true);
    }
  }

  if (p === '/api/v1/app-user/update-profile' && method === 'POST') return ok(true);
  if (p === '/api/v1/app-user/resend-email-confirmation' && method === 'POST') return ok(true);
  if (p === '/api/v1/app-user/confirm-email' && method === 'POST') return ok(true);

  if (p === '/api/v1/link-manager/paginated') return ok(paginate(manualLinks, page, pageSize));
  if (
    p === '/api/v1/link-manager/user-to-mod' ||
    p === '/api/v1/mod-to-module' ||
    p === '/api/v1/nexus-mods-user-to-module'
  ) {
    const type = p.endsWith('user-to-mod')
      ? 'UserMod'
      : p.endsWith('mod-to-module')
        ? 'ModModule'
        : 'UserModule';
    // Each link family shapes its request differently; UserModule uses query params only, no body.
    const from =
      type === 'ModModule'
        ? String(body?.providerModId ?? '')
        : type === 'UserMod'
          ? String(body?.userId ?? '')
          : String(q.get('user-id') ?? '');
    const to =
      type === 'ModModule'
        ? String(body?.moduleId ?? '')
        : type === 'UserMod'
          ? String(body?.providerModId ?? body?.modId ?? '')
          : String(q.get('module-id') ?? '');
    if (method === 'POST') {
      manualLinks = [
        ...manualLinks,
        {
          type,
          from,
          to,
          kind: 'Manual',
          provider: body?.provider == null ? null : String(body.provider),
          by: '31179975',
          date: new Date().toISOString(),
          fromName: from,
          toName: to,
          byName: 'Pickysaurus',
        },
      ];
    }
    if (method === 'DELETE') {
      manualLinks = manualLinks.filter((l) => !(l.type === type && l.from === from && l.to === to));
    }
    return ok(true);
  }

  if (p === '/api/v1/quartz/Jobs') return ok(quartzJobs);
  if (p === '/api/v1/quartz/Executing') return ok([DEMO_RUNNING_RUN]);
  if (p === '/api/v1/quartz-job/paginated') {
    const job = /JobName==([^,]+)/.exec(q.get('filters') ?? '')?.[1];
    const status = q.get('status');
    const statusOf = (r: { isSuccess: boolean | null; runInstanceId: string }) =>
      r.isSuccess === true
        ? 'Succeeded'
        : r.isSuccess === false
          ? 'Failed'
          : r.runInstanceId === DEMO_RUNNING_RUN
            ? 'Running'
            : 'Interrupted';
    const rows = quartzExecutionLog(quartzJobs).filter(
      // Demo job ids carry a "group." prefix; execution rows hold the bare job name.
      (r) => (!job || r.jobName === job.split('.').pop()) && (!status || statusOf(r) === status),
    );
    return ok(paginate(rows, page, pageSize));
  }
  const execution = /^\/api\/v1\/quartz-job\/(\d+)(\/Output)?$/.exec(p);
  if (execution) {
    const row = quartzExecutionLog(quartzJobs).find((r) => r.logId === Number(execution[1]));
    if (!row) return ok(null);
    return ok(execution[2] ? quartzRunOutput(row, Number(q.get('after') ?? 0)) : row);
  }
  // All three job commands identify the job by the `job-id` query param and send no body.
  if (
    (p === '/api/v1/quartz/Jobs/Pause' || p === '/api/v1/quartz/Jobs/Resume') &&
    method === 'POST'
  ) {
    const paused = p.endsWith('Pause');
    const jobId = String(q.get('job-id') ?? '');
    quartzJobs = quartzJobs.map((j) =>
      j.jobId === jobId
        ? { ...j, state: paused ? 'Paused' : 'Idle', nextRun: paused ? null : daysAgoIso(-0.1) }
        : j,
    );
    return ok(true);
  }
  if (p === '/api/v1/quartz/Triggers' && method === 'POST') {
    // Triggering only marks the job as just-run.
    const jobId = String(q.get('job-id') ?? '');
    quartzJobs = quartzJobs.map((j) =>
      j.jobId === jobId ? { ...j, lastRun: new Date().toISOString() } : j,
    );
    return ok(true);
  }

  if (p === '/api/v1/role-manager/grants') {
    if (method === 'POST') {
      const userId = String(body?.userId ?? '');
      const role = String(body?.role ?? 'user');
      const existing = roleGrants.find((g) => g.userId === userId);
      const row = {
        userId,
        userName:
          existing?.userName ??
          directoryUsers('', roleGrants).find((u) => u.userId === userId)?.name ??
          userId,
        role,
        grantedVia: 'NexusMods',
        grantedBy: '31179975',
        grantedByName: 'Pickysaurus',
        grantedAt: new Date().toISOString(),
      };
      roleGrants = existing
        ? roleGrants.map((g) => (g.userId === userId ? row : g))
        : [...roleGrants, row];
      return ok(true);
    }
    if (method === 'DELETE') {
      const userId = String(body?.userId ?? q.get('user-id') ?? '');
      roleGrants = roleGrants.filter((g) => g.userId !== userId);
      return ok(true);
    }
    return ok(roleGrants);
  }
  if (p === '/api/v1/role-manager/directory')
    return ok(directoryUsers(q.get('search') ?? q.get('query') ?? '', roleGrants));
  if (p === '/api/v1/role-manager/send-test-email' && method === 'POST') return ok(true);

  if (p === '/api/v1/statistics/top-exceptions') return ok(topExceptions(q.get('days')));
  if (p === '/api/v1/statistics/involved-modules')
    return ok(
      involvedModules(
        q.getAll('game-versions').filter(Boolean),
        q.getAll('module-ids').filter(Boolean),
      ),
    );
  if (p === '/api/v1/statistics/crash-reports-per-day') return ok(crashReportsPerDate(q, 'day'));
  if (p === '/api/v1/statistics/crash-reports-per-month')
    return ok(crashReportsPerDate(q, 'month'));

  if (p === '/api/v1/autocomplete/module-ids') return ok(suggest(MODULE_IDS, q.get('module-id')));
  if (p === '/api/v1/autocomplete/module-versions')
    return ok(suggestModuleVersions(q.get('module-version'), q.get('module-id')));
  if (p === '/api/v1/autocomplete/exception-types')
    return ok(suggest(EXCEPTION_TYPES, q.get('exception-type')));
  if (p === '/api/v1/autocomplete/game-versions')
    return ok(suggest(GAME_VERSIONS, q.get('game-version')));
  if (p === '/api/v1/autocomplete/mod-names') {
    const s = (q.get('mod-name') ?? '').trim().toLowerCase();
    if (s.length < 2) return ok([]);
    return ok(
      MOD_NAMES.filter((m) => m.name.toLowerCase().includes(s))
        .sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0))
        .slice(0, AUTOCOMPLETE_TAKE),
    );
  }

  // Unknown endpoint: empty success so demo never hits the 401 logout path.
  return ok(null);
}

function setStatus(ids: string[], status: unknown, comment: unknown): void {
  const idSet = new Set(ids);
  const s = status == null ? undefined : String(status);
  reports = reports.map((r) =>
    idSet.has(r.id)
      ? { ...r, status: s ?? r.status, comment: comment == null ? r.comment : String(comment) }
      : r,
  );
}

/** Group-level resolution: one value per fingerprint, mirrored onto every member of it. */
function setFingerprintStatus(fingerprint: string, status: unknown): void {
  if (status == null) return;
  const next = String(status);
  reports = reports.map((r) =>
    r.fingerprint === fingerprint ? { ...r, fingerprintStatus: next } : r,
  );
}

function safeParse(text: string): Record<string, unknown> | undefined {
  try {
    const parsed = JSON.parse(text);
    return typeof parsed === 'object' && parsed !== null
      ? (parsed as Record<string, unknown>)
      : undefined;
  } catch {
    return undefined;
  }
}
