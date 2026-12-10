// Demo content for the screens outside Crash Reports: mod list, Profile cards, Tools screens.
// Shapes mirror the backend models in src/api/generated/model. Counts derive from the seeded crash
// reports; everything else is deterministic.

import { MODULE_VERSIONS_BY_ID, MOD_LISTINGS, type DemoReport } from './data';

/** Deterministic 0..1 generator. */
function mulberry32(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const dayMs = 86_400_000;
export const daysAgoIso = (days: number) => new Date(Date.now() - days * dayMs).toISOString();
const daysAgoDay = (days: number) => daysAgoIso(days).slice(0, 10);

interface DemoModSource {
  provider: string;
  id: string;
  name: string;
  linkType: string;
}
interface DemoModModule {
  id: string;
  prov: string;
  providers: string[];
}
interface DemoMod {
  key: string;
  modId: string;
  name: string;
  sources: DemoModSource[];
  modules: DemoModModule[];
  sharedWith: string[];
  reports: number;
}

// Resolved from MOD_LISTINGS so listing ids stay in sync with crash-search autocomplete.
function nexusListing(name: string, linkType = 'ByAPIConfirmation'): DemoModSource {
  const listing = MOD_LISTINGS.find((l) => l.name === name);
  if (!listing) throw new Error(`demo seed: no MOD_LISTINGS entry named ${name}`);
  return { provider: listing.provider, id: listing.providerModId, name: listing.name, linkType };
}

// Module ids must match the seeded crash reports so a mod row's "Crash reports" filter matches.
const MOD_SEED: Array<Omit<DemoMod, 'reports'>> = [
  {
    key: 'demo-mod-1',
    modId: '1',
    name: 'Harmony',
    sources: [
      nexusListing('Harmony'),
      {
        provider: 'GitHubRepository',
        id: 'BUTR/Bannerlord.Harmony',
        name: 'Bannerlord.Harmony',
        linkType: 'BySystem',
      },
    ],
    modules: [
      { id: 'Bannerlord.Harmony', prov: 'Auto', providers: ['NexusModsMod', 'GitHubRepository'] },
    ],
    sharedWith: [],
  },
  {
    key: 'demo-mod-2',
    modId: '2',
    name: 'ButterLib',
    sources: [nexusListing('ButterLib')],
    modules: [{ id: 'Bannerlord.ButterLib', prov: 'Auto', providers: ['NexusModsMod'] }],
    sharedWith: ['Aragas'],
  },
  {
    key: 'demo-mod-3',
    modId: '3',
    name: 'UIExtenderEx',
    sources: [
      nexusListing('UIExtenderEx'),
      {
        provider: 'SteamWorkshopItem',
        id: '2859238197',
        name: 'UIExtenderEx',
        linkType: 'ByStaff',
      },
    ],
    modules: [{ id: 'Bannerlord.UIExtenderEx', prov: 'Manual', providers: ['NexusModsMod'] }],
    sharedWith: [],
  },
  {
    key: 'demo-mod-4',
    modId: '4',
    name: 'Mod Configuration Menu',
    sources: [nexusListing('Mod Configuration Menu')],
    // Pending: linked by the author but not yet confirmed against a release.
    modules: [{ id: 'Bannerlord.MBOptionScreen', prov: 'Pending', providers: ['NexusModsMod'] }],
    sharedWith: [],
  },
];

/** Report counts derive from the seeded crash reports involving each mod's modules. */
export function seedMods(reports: DemoReport[]): DemoMod[] {
  return MOD_SEED.map((m) => ({
    ...m,
    modules: m.modules.map((mod) => ({ ...mod })),
    sources: m.sources.map((s) => ({ ...s })),
    reports: reports.filter((r) => m.modules.some((mod) => r.involvedModuleIds.includes(mod.id)))
      .length,
  }));
}

/** Merge candidates: every other mod, as the real endpoint offers. */
export function mergeTargetsFor(mods: DemoMod[], modId: string) {
  return mods
    .filter((m) => m.modId !== modId)
    .map((m) => ({
      key: m.key,
      modId: m.modId,
      name: m.name,
      providers: [...new Set(m.sources.map((s) => s.provider))],
    }));
}

/** Exposed Mods: which modules each provider listing exposes, newest link first. */
export function exposedMods(mods: DemoMod[]) {
  const out = mods.flatMap((m) =>
    m.sources
      .filter((s) => s.provider === 'NexusModsMod')
      .map((s, i) => ({
        modId: s.id,
        name: s.name,
        modules: m.modules.map((mod, j) => ({
          moduleId: mod.id,
          linkedAt: daysAgoIso(30 + i * 3 + j),
        })),
        firstModuleId: m.modules[0]?.id ?? '',
        lastLinkedAt: daysAgoIso(30 + i * 3),
      })),
  );
  return out;
}

export function distributedByOthers() {
  return [
    {
      provider: 'SteamWorkshopItem',
      providerModId: '2778905608',
      name: 'Bannerlord Tweaks Collection',
      moduleIds: ['Bannerlord.Harmony'],
    },
  ];
}

/** Module version uploads, for the release markers on the activity chart. */
export function modReleases(moduleId: string) {
  const versions = MODULE_VERSIONS_BY_ID[moduleId];
  if (!versions) return [];
  return versions.map((version, i) => ({
    moduleId,
    moduleVersion: version,
    uploadedAt: daysAgoIso(120 - i * 35),
  }));
}

interface DemoApiKey {
  id: string;
  name: string;
  keyPrefix: string;
  createdAt: string;
  lastUsedAt: string | null;
  revokedAt: string | null;
}

export function seedApiKeys(): DemoApiKey[] {
  return [
    {
      id: 'demo-key-1',
      name: 'CI upload',
      keyPrefix: 'butr_ci_9f2a',
      createdAt: daysAgoIso(96),
      lastUsedAt: daysAgoIso(1),
      revokedAt: null,
    },
    {
      id: 'demo-key-2',
      name: 'Local testing',
      keyPrefix: 'butr_dev_41c7',
      createdAt: daysAgoIso(12),
      lastUsedAt: null,
      revokedAt: null,
    },
  ];
}

interface DemoWebhook {
  subscriptionId: string;
  name: string;
  url: string;
  eventTypes: string[];
  enabled: boolean;
  consecutiveFailures: number;
  createdAt: string;
  updatedAt: string;
}

export function seedWebhooks(): DemoWebhook[] {
  return [
    {
      subscriptionId: 'demo-hook-1',
      name: 'Team Discord',
      url: 'https://discord.com/api/webhooks/000000/demo-endpoint',
      eventTypes: ['NewCrashReportFingerprint', 'WebhookDisabled'],
      enabled: true,
      consecutiveFailures: 0,
      createdAt: daysAgoIso(64),
      updatedAt: daysAgoIso(9),
    },
    // Auto-disabled after repeated failures.
    {
      subscriptionId: 'demo-hook-2',
      name: 'Old staging relay',
      url: 'https://staging.example.invalid/butr-hook',
      eventTypes: ['NewCrashReport'],
      enabled: false,
      consecutiveFailures: 12,
      createdAt: daysAgoIso(210),
      updatedAt: daysAgoIso(31),
    },
  ];
}

export function webhookDeliveries(subscriptionId: string) {
  if (subscriptionId === 'demo-hook-2') {
    return [
      {
        deliveryId: 'demo-delivery-9',
        eventId: 'demo-event-9',
        eventType: 'NewCrashReport',
        status: 'Dead',
        attempts: 6,
        nextAttemptAt: daysAgoIso(31),
        lastAttemptAt: daysAgoIso(31),
        lastError: 'Post "https://staging.example.invalid/butr-hook": dial tcp: no such host',
        createdAt: daysAgoIso(32),
      },
    ];
  }
  return [
    {
      deliveryId: 'demo-delivery-1',
      eventId: 'demo-event-1',
      eventType: 'NewCrashReportFingerprint',
      status: 'Sent',
      attempts: 1,
      nextAttemptAt: daysAgoIso(2),
      lastAttemptAt: daysAgoIso(2),
      lastError: null,
      createdAt: daysAgoIso(2),
    },
    {
      deliveryId: 'demo-delivery-2',
      eventId: 'demo-event-2',
      eventType: 'NewCrashReportFingerprint',
      status: 'Pending',
      attempts: 2,
      nextAttemptAt: daysAgoIso(-0.02),
      lastAttemptAt: daysAgoIso(0.01),
      lastError: 'HTTP 502 Bad Gateway',
      createdAt: daysAgoIso(0.05),
    },
  ];
}

/** Every NotificationType the backend enumerates, minus the `None` sentinel. */
const NOTIFICATION_TYPES = [
  'NewCrashReportFingerprint',
  'NewCrashReport',
  'IntegrationLinked',
  'IntegrationUnlinked',
  'RoleGranted',
  'ModuleIdDistributedByAnotherAuthor',
  'IntegrationNeedsReauth',
  'WebhookDisabled',
] as const;

interface DemoNotificationPrefs {
  preferences: Array<{ type: string; email: boolean; discord: boolean }>;
  discordMode: string;
  discordWebhookUrl: string | null;
  emailAvailable: boolean;
  discordLinked: boolean;
}

export function seedNotificationPrefs(): DemoNotificationPrefs {
  return {
    preferences: NOTIFICATION_TYPES.map((type, i) => ({
      type,
      email: i % 3 !== 2,
      discord: i % 2 === 0,
    })),
    discordMode: 'DirectMessage',
    discordWebhookUrl: null,
    emailAvailable: true,
    discordLinked: true,
  };
}

interface DemoIntegration {
  type: string;
  externalId: string;
  name: string | null;
  profileUrl: string | null;
  invalidatedAt: string | null;
}

// Identities and external ids must match `makeDemoProfile()`.
export function seedIntegrations(): DemoIntegration[] {
  return [
    // NexusMods is the sign-in identity and is always present.
    {
      type: 'NexusMods',
      externalId: '31179975',
      name: 'Pickysaurus',
      profileUrl: 'https://www.nexusmods.com/users/31179975',
      invalidatedAt: null,
    },
    {
      type: 'Discord',
      externalId: '298104766976262144',
      name: 'pickysaurus',
      profileUrl: null,
      invalidatedAt: null,
    },
    // Invalidated: needs re-auth.
    {
      type: 'GitHub',
      externalId: '70154654',
      name: 'pickysaurus',
      profileUrl: 'https://github.com/pickysaurus',
      invalidatedAt: daysAgoIso(4),
    },
  ];
}

// Discord and GOG are identity-only and own no listings.
export function listingProviderFor(integrationType: string): string | null {
  switch (integrationType) {
    case 'NexusMods':
      return 'NexusModsMod';
    case 'GitHub':
      return 'GitHubRepository';
    case 'Steam':
      return 'SteamWorkshopItem';
    default:
      return null;
  }
}

/** The listings an integration confirmed, which detaching releases. */
export function detachPreview(mods: DemoMod[], integrationType: string) {
  const provider = listingProviderFor(integrationType);
  if (!provider) return [];
  return mods.flatMap((m) =>
    m.sources
      .filter((s) => s.provider === provider)
      .map((s) => ({
        provider: s.provider,
        providerModId: s.id,
        listingName: s.name,
        modId: m.modId,
        modName: m.name,
      })),
  );
}

interface DemoManualLink {
  type: string;
  from: string;
  to: string;
  kind: string;
  provider: string | null;
  by: string;
  date: string;
  fromName: string | null;
  toName: string | null;
  byName: string | null;
}

export function seedManualLinks(): DemoManualLink[] {
  return [
    {
      type: 'ModModule',
      from: '2006',
      to: 'Bannerlord.Harmony',
      kind: 'Manual',
      provider: 'NexusModsMod',
      by: '31179975',
      date: daysAgoIso(21),
      fromName: 'Harmony',
      toName: 'Bannerlord.Harmony',
      byName: 'Pickysaurus',
    },
    {
      type: 'UserMod',
      from: '31179975',
      to: '2018',
      kind: 'Manual',
      provider: 'NexusModsMod',
      by: '31179975',
      date: daysAgoIso(13),
      fromName: 'Pickysaurus',
      toName: 'ButterLib',
      byName: 'Pickysaurus',
    },
    {
      type: 'UserModule',
      from: '20263381',
      to: 'Bannerlord.UIExtenderEx',
      kind: 'Manual',
      provider: null,
      by: '31179975',
      date: daysAgoIso(5),
      fromName: 'Aragas',
      toName: 'Bannerlord.UIExtenderEx',
      byName: 'Pickysaurus',
    },
  ];
}

interface DemoQuartzJob {
  jobId: string;
  klass: string;
  cron: string | null;
  lastRun: string | null;
  nextRun: string | null;
  state: string;
}

export function seedQuartzJobs(): DemoQuartzJob[] {
  return [
    {
      jobId: '1.CrashReportSearchReconciliationJob',
      klass: 'BUTR.Site.NexusMods.Server.Jobs.CrashReportSearchReconciliationJob',
      cron: '0 0 */6 * * ?',
      lastRun: daysAgoIso(0.2),
      nextRun: daysAgoIso(-0.05),
      state: 'Idle',
    },
    {
      jobId: '1.NexusModsModFileProcessorJob',
      klass: 'BUTR.Site.NexusMods.Server.Jobs.NexusModsModFileProcessorJob',
      cron: '0 */15 * * * ?',
      lastRun: daysAgoIso(0.005),
      nextRun: daysAgoIso(-0.008),
      state: 'Running',
    },
    {
      jobId: '1.AutocompleteProcessorProcessorJob',
      klass: 'BUTR.Site.NexusMods.Server.Jobs.AutocompleteProcessorProcessorJob',
      cron: '0 30 3 * * ?',
      lastRun: daysAgoIso(2.4),
      nextRun: null,
      state: 'Paused',
    },
    {
      jobId: '0.GitHubWebhookEventSweepJob',
      klass: 'BUTR.Site.NexusMods.Server.Jobs.GitHubWebhookEventSweepJob',
      cron: '0 0 4 * * ?',
      lastRun: null,
      nextRun: daysAgoIso(-0.6),
      state: 'Idle',
    },
  ];
}

// The demo's one live run: unfinished, and listed by /quartz/Executing.
export const DEMO_RUNNING_RUN = 'demo-run-1';

export function quartzExecutionLog(jobs: DemoQuartzJob[]) {
  const rows = [
    { ok: null as boolean | null, retry: 0, err: null as string | null, ago: 0.002, manual: true },
    { ok: true, retry: 0, err: null as string | null, ago: 0.2, manual: false },
    { ok: true, retry: 2, err: null as string | null, ago: 0.45, manual: false },
    {
      ok: false,
      retry: 3,
      err: 'Npgsql.NpgsqlException: Timeout during read attempt',
      ago: 1.1,
      manual: false,
    },
    { ok: null as boolean | null, retry: 0, err: null as string | null, ago: 1.8, manual: false },
    { ok: true, retry: 0, err: null as string | null, ago: 2.4, manual: true },
  ];
  return rows.map((r, i) => {
    const job = jobs[i % jobs.length];
    const [group, name] = job.jobId.split('.');
    return {
      tenantId: 1,
      logId: i + 1,
      runInstanceId: `demo-run-${i + 1}`,
      jobName: name,
      jobGroup: group,
      triggerName: r.manual ? `Manual:${name}:31179975:demo${i}` : `trigger-${name}-${group}`,
      triggerGroup: group,
      fireTimeUtc: daysAgoIso(r.ago),
      // NodaTime Duration in the "h:mm:ss.fff" form the client parses.
      jobRunTime: r.ok === null ? '0:00:00' : `0:00:0${1 + (i % 8)}.${100 + i}`,
      scheduleFireTimeUtc: daysAgoIso(r.ago),
      retryCount: r.retry,
      isSuccess: r.ok,
      isException: r.ok === false,
      isVetoed: false,
      errorMessage: r.err,
      executionLogDetail: r.err
        ? {
            executionDetails: null,
            errorCode: -2147467259,
            errorStackTrace: `Quartz.JobExecutionException: ${r.err}\n   at BUTR.Site.NexusMods.Server.Jobs.${name}.Execute(IJobExecutionContext context)`,
            errorHelpLink: null,
          }
        : null,
      result: r.ok ? 'Completed' : null,
      returnCode: r.ok ? '0' : r.ok === false ? '1' : null,
      dateAddedUtc: daysAgoIso(r.ago),
    };
  });
}

const DEMO_LOG_MESSAGES = [
  ['Information', 'Starting run'],
  ['Information', 'Fetched 250 items from the provider'],
  ['Debug', 'Batch 1 of 3 queued'],
  ['Information', 'Processed batch 1 of 3'],
  ['Warning', 'Item 48213 returned 429; retrying after 2s'],
  ['Information', 'Processed batch 2 of 3'],
  ['Information', 'Processed batch 3 of 3'],
  ['Information', 'Run finished: 250 processed, 0 failed'],
] as const;

const demoStarted = Date.now();

/** A finished run's log; the live run gains a line every second since the demo loaded. */
export function quartzRunOutput(
  run: { runInstanceId: string; isSuccess: boolean | null; fireTimeUtc: string; jobName: string },
  after: number,
) {
  if (run.isSuccess === null && run.runInstanceId !== DEMO_RUNNING_RUN)
    return { lines: [], isLive: false, isTruncated: false };

  const live = run.runInstanceId === DEMO_RUNNING_RUN;
  const count = live
    ? Math.min(200, 3 + Math.floor((Date.now() - demoStarted) / 1000))
    : DEMO_LOG_MESSAGES.length;
  const start = Date.parse(run.fireTimeUtc);
  const lines = Array.from({ length: count }, (_, i) => {
    const [level, message] = live
      ? i % 9 === 8
        ? (['Warning', `Item ${48000 + i} returned 429; retrying after 2s`] as const)
        : (['Information', `Processed item ${i + 1}`] as const)
      : run.isSuccess === false && i === DEMO_LOG_MESSAGES.length - 1
        ? (['Error', 'Npgsql.NpgsqlException: Timeout during read attempt'] as const)
        : DEMO_LOG_MESSAGES[i];
    return {
      number: i + 1,
      timestamp: new Date(start + i * 850).toISOString(),
      level,
      category: `BUTR.Site.NexusMods.Server.Jobs.${run.jobName}`,
      message,
    };
  }).filter((l) => l.number > after);
  return { lines, isLive: live, isTruncated: false };
}

interface DemoRoleGrant {
  userId: string;
  userName: string;
  role: string;
  grantedVia: string;
  grantedBy: string | null;
  grantedByName: string | null;
  grantedAt: string | null;
}

export function seedRoleGrants(): DemoRoleGrant[] {
  return [
    {
      userId: '20263381',
      userName: 'Aragas',
      role: 'administrator',
      grantedVia: 'NexusMods',
      grantedBy: '31179975',
      grantedByName: 'Pickysaurus',
      grantedAt: daysAgoIso(180),
    },
    {
      userId: '44556677',
      userName: 'Vhaegar',
      role: 'moderator',
      grantedVia: 'Discord',
      grantedBy: '20263381',
      grantedByName: 'Aragas',
      grantedAt: daysAgoIso(45),
    },
  ];
}

export function directoryUsers(search: string, grants: DemoRoleGrant[]) {
  const people = [
    {
      userId: '31179975',
      name: 'Pickysaurus',
      identities: [{ type: 'NexusMods', externalId: '31179975', name: 'Pickysaurus' }],
    },
    {
      userId: '20263381',
      name: 'Aragas',
      identities: [
        { type: 'NexusMods', externalId: '20263381', name: 'Aragas' },
        { type: 'GitHub', externalId: '20263381', name: 'Aragas' },
      ],
    },
    {
      userId: '44556677',
      name: 'Vhaegar',
      identities: [{ type: 'Discord', externalId: '44556677', name: 'vhaegar' }],
    },
    {
      userId: '99887766',
      name: 'Bloc',
      identities: [{ type: 'NexusMods', externalId: '99887766', name: 'Bloc' }],
    },
  ];
  const q = search.trim().toLowerCase();
  const byUser = new Map(grants.map((g) => [g.userId, g.role]));
  return people
    .filter((p) => q.length === 0 || p.name.toLowerCase().includes(q))
    .map((p) => ({ ...p, role: byUser.get(p.userId) ?? 'user' }));
}

interface DemoModStats {
  total_downloads: number;
  mod_page_views: Record<string, number>;
  mod_daily_counts: Record<string, number>;
  mod_monthly_unique_downloads: Record<string, number>;
}

// Stands in for staticstats.nexusmods.com/mod_monthly_stats/{gameId}/{modId}.json, which the
// activity screen fetches directly (bypassing apiFetch). Monthly uniques are cumulative, as in the
// real feed.
export function modStats(gameId: number, modId: number, days = 400): DemoModStats {
  const rand = mulberry32(gameId * 1_000_003 + modId);
  const releaseDays = new Set([120, 85, 50, 15].map((d) => daysAgoDay(d)));

  const daily: Record<string, number> = {};
  const views: Record<string, number> = {};
  let total = 0;

  for (let d = days; d >= 0; d--) {
    const day = daysAgoDay(d);
    const weekday = new Date(`${day}T00:00:00Z`).getUTCDay();
    const weekend = weekday === 0 || weekday === 6 ? 1.35 : 1;
    const age = 0.45 + 0.55 * (1 - d / days);
    const spike = releaseDays.has(day) ? 3.2 : 1;
    const base = 40 + (modId % 7) * 12;
    const count = Math.max(1, Math.round(base * weekend * age * spike * (0.75 + rand() * 0.5)));
    daily[day] = count;
    views[day] = Math.round(count * (2.6 + rand() * 1.2));
    total += count;
  }

  // Cumulative uniques at each month boundary, ~62% of downloads.
  const monthly: Record<string, number> = {};
  let running = 0;
  for (const [day, count] of Object.entries(daily).sort(([a], [b]) => a.localeCompare(b))) {
    running += count;
    monthly[`${day.slice(0, 7)}-01`] = Math.round(running * 0.62);
  }

  return {
    total_downloads: total,
    mod_page_views: views,
    mod_daily_counts: daily,
    mod_monthly_unique_downloads: monthly,
  };
}
