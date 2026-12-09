import { describe, it, expect } from 'vitest';
import { resolveDemoRequest } from './index';
import { modStats } from './userData';
import { makeDemoProfile } from '@/lib/auth/demoProfile';

interface Report {
  id: string;
  status: string;
  exceptionType: string;
}
interface Paged {
  items: Report[];
  metadata: { currentPage: number; totalPages: number; pageSize: number; totalCount: number };
}
interface Group {
  fingerprint: string;
  count: number;
}
interface GroupDetail extends Group {
  exceptionType: string;
  topModule: string;
  gameVersions: string[];
}

// The resolver holds module-level session state, so these run in sequence.
describe('demo request resolver', () => {
  const get = <T>(path: string): T => resolveDemoRequest(path, { method: 'GET' }).value as T;

  it('serves paginated reports with backend-shaped paging metadata', () => {
    const v = get<Paged>('/api/v1/crash-reports/paginated?page=1&page-size=25');
    expect(Array.isArray(v.items)).toBe(true);
    expect(v.items.length).toBeGreaterThan(0);
    expect(v.metadata).toMatchObject({ currentPage: 1, pageSize: 25 });
    expect(v.items[0]).toHaveProperty('exceptionType');
  });

  it('applies the Status==New filter (the "All new" view)', () => {
    const all = get<Paged>('/api/v1/crash-reports/paginated').items.length;
    const news = get<Paged>('/api/v1/crash-reports/paginated?filters=Status==New').items;
    expect(news.every((r) => r.status.toLowerCase() === 'new')).toBe(true);
    expect(news.length).toBeLessThan(all);
  });

  it('groups by fingerprint with counts', () => {
    const groups = get<{ items: Group[] }>('/api/v1/crash-reports/grouped').items;
    expect(groups.length).toBeGreaterThan(0);
    expect(groups[0]).toHaveProperty('fingerprint');
    expect(groups[0].count).toBeGreaterThanOrEqual(1);
  });

  // The exact type filter is a different term from the free-text `Exception@=*` search.
  it('applies the exact ExceptionType filter', () => {
    const all = get<Paged>('/api/v1/crash-reports/paginated').items;
    const type = all[0].exceptionType;
    const hits = get<Paged>(`/api/v1/crash-reports/paginated?filters=ExceptionType==${type}`).items;
    expect(hits.length).toBeGreaterThan(0);
    expect(hits.every((r) => r.exceptionType === type)).toBe(true);
    expect(hits.length).toBeLessThan(all.length);
  });

  it('applies group-level filters to the grouped view', () => {
    const groups = get<{ items: GroupDetail[] }>('/api/v1/crash-reports/grouped').items;
    expect(groups.length).toBeGreaterThan(1);

    const one = groups[0];
    const byFp = get<{ items: GroupDetail[] }>(
      `/api/v1/crash-reports/grouped?filters=Fingerprint==${one.fingerprint}`,
    ).items;
    expect(byFp).toHaveLength(1);
    expect(byFp[0].fingerprint).toBe(one.fingerprint);
    // Aggregates stay group-wide, as in the backend's rollup.
    expect(byFp[0].count).toBe(one.count);

    const byType = get<{ items: GroupDetail[] }>(
      `/api/v1/crash-reports/grouped?filters=ExceptionType==${one.exceptionType}`,
    ).items;
    expect(byType.length).toBeGreaterThan(0);
    expect(byType.every((g) => g.exceptionType === one.exceptionType)).toBe(true);
    expect(byType.length).toBeLessThan(groups.length);

    // Seed data must include both multi-build and single-build groups.
    expect(groups.some((g) => g.gameVersions.length > 1)).toBe(true);
    expect(groups.some((g) => g.gameVersions.length === 1)).toBe(true);

    // A group can span several game versions, so the filter means "has a report on that version".
    const game = one.gameVersions[0];
    const byGame = get<{ items: GroupDetail[] }>(
      `/api/v1/crash-reports/grouped?filters=GameVersion==${game}`,
    ).items;
    expect(byGame.length).toBeGreaterThan(0);
    expect(byGame.every((g) => g.gameVersions.includes(game))).toBe(true);

    const byModule = get<{ items: GroupDetail[] }>(
      `/api/v1/crash-reports/grouped?filters=Module@=${one.topModule}`,
    ).items;
    expect(byModule.some((g) => g.fingerprint === one.fingerprint)).toBe(true);
    expect(byModule.length).toBeLessThan(groups.length);
  });

  // There is no batch endpoint on the server; the demo must not invent one.
  it('a single status update persists and re-filters', () => {
    const news = get<Paged>('/api/v1/crash-reports/paginated?filters=Status==New').items;
    const before = news.length;

    resolveDemoRequest('/api/v1/crash-reports', {
      method: 'PATCH',
      body: JSON.stringify({ crashReportId: news[0].id, status: 'Fixed', comment: null }),
    });

    const after = get<Paged>('/api/v1/crash-reports/paginated?filters=Status==New').items.length;
    expect(after).toBe(before - 1);
  });

  it('applies the FingerprintStatus filter the list view sends', () => {
    const all = get<Paged>('/api/v1/crash-reports/paginated').items as Array<
      Report & { fingerprintStatus: string }
    >;
    expect(all.every((r) => typeof r.fingerprintStatus === 'string')).toBe(true);

    const hits = get<Paged>('/api/v1/crash-reports/paginated?filters=FingerprintStatus==Fixed')
      .items as Array<Report & { fingerprintStatus: string }>;
    expect(hits.length).toBeGreaterThan(0);
    expect(hits.every((r) => r.fingerprintStatus === 'Fixed')).toBe(true);
    expect(hits.length).toBeLessThan(all.length);
  });

  it('applies the ModPairs filter through the modules that listing ships', () => {
    const all = get<Paged>('/api/v1/crash-reports/paginated').items;
    const hits = get<Paged>('/api/v1/crash-reports/paginated?filters=ModPairs@=NexusModsMod_2006')
      .items as Array<Report & { involvedModuleIds: string[] }>;
    expect(hits.length).toBeGreaterThan(0);
    expect(hits.every((r) => r.involvedModuleIds.includes('Bannerlord.Harmony'))).toBe(true);
    expect(hits.length).toBeLessThan(all.length);
  });

  // A report's own status and its group's resolution are separate columns; 'Unresolved' is not a
  // CrashReportStatus value.
  it('resolving a group sets only the fingerprint status, leaving report statuses alone', () => {
    const groups = get<{ items: Array<Group & { status: string }> }>(
      '/api/v1/crash-reports/grouped',
    ).items;
    const target = groups.find((g) => g.status !== 'NotMyFault')!;
    const membersBefore = get<Paged>(
      `/api/v1/crash-reports/paginated?filters=Fingerprint==${target.fingerprint}`,
    ).items;
    const statusesBefore = membersBefore.map((r) => r.status);

    resolveDemoRequest('/api/v1/crash-reports/group-resolve', {
      method: 'PATCH',
      body: JSON.stringify({
        fingerprint: target.fingerprint,
        status: 'NotMyFault',
        comment: null,
      }),
    });

    const membersAfter = get<Paged>(
      `/api/v1/crash-reports/paginated?filters=Fingerprint==${target.fingerprint}`,
    ).items as Array<Report & { fingerprintStatus: string }>;
    expect(membersAfter.every((r) => r.fingerprintStatus === 'NotMyFault')).toBe(true);
    const after = get<{ items: Array<Group & { status: string }> }>(
      '/api/v1/crash-reports/grouped',
    ).items.find((g) => g.fingerprint === target.fingerprint)!;
    expect(after.status).toBe('NotMyFault');
    expect(membersAfter.map((r) => r.status)).toEqual(statusesBefore);
  });

  it('sorts by both status columns instead of ignoring the header', () => {
    const asc = get<Paged>('/api/v1/crash-reports/paginated?sorts=FingerprintStatus')
      .items as Array<Report & { fingerprintStatus: string }>;
    const desc = get<Paged>('/api/v1/crash-reports/paginated?sorts=-FingerprintStatus')
      .items as Array<Report & { fingerprintStatus: string }>;
    expect(asc.map((r) => r.fingerprintStatus)).toEqual(
      [...asc.map((r) => r.fingerprintStatus)].sort(),
    );
    expect(desc[0].fingerprintStatus).not.toBe(asc[0].fingerprintStatus);

    const grouped = get<{ items: Array<Group & { status: string }> }>(
      '/api/v1/crash-reports/grouped?sorts=Status',
    ).items;
    expect(grouped.map((g) => g.status)).toEqual([...grouped.map((g) => g.status)].sort());
  });

  it('answers only the endpoints the server actually exposes', () => {
    // Empty success rather than an error, so demo mode never hits the 401 logout path.
    expect(get('/api/v1/some/unmapped/endpoint')).toBeNull();
    // No batch endpoint exists on the server.
    expect(
      resolveDemoRequest('/api/v1/crash-reports/batch', {
        method: 'PATCH',
        body: JSON.stringify({ crashReportIds: ['x'], status: 'Fixed', comment: null }),
      }).value,
    ).toBeNull();
  });
});

// Report counts, module ids and identities all derive from the shared crash seed and demo profile.
describe('demo user content', () => {
  const get = <T>(path: string): T => resolveDemoRequest(path, { method: 'GET' }).value as T;
  interface DemoModRow {
    modId: string;
    name: string;
    reports: number;
    sources: Array<{ provider: string; id: string }>;
    modules: Array<{ id: string; prov: string }>;
  }
  const mods = () =>
    get<{ items: DemoModRow[] }>('/api/v1/user/mods/paginated?page=1&page-size=50').items;

  it('serves mods whose report counts match the crash reports involving them', () => {
    const reports = (
      resolveDemoRequest('/api/v1/crash-reports/paginated?page-size=500', { method: 'GET' })
        .value as { items: Array<{ involvedModuleIds: string[] }> }
    ).items;
    const list = mods();
    expect(list.length).toBeGreaterThan(0);
    for (const mod of list) {
      const expected = reports.filter((r) =>
        mod.modules.some((m) => r.involvedModuleIds.includes(m.id)),
      ).length;
      expect(mod.reports).toBe(expected);
    }
  });

  it('uses module ids that the crash reports actually contain', () => {
    const moduleIds = new Set(
      get<string[]>('/api/v1/autocomplete/module-ids?module-id=Bannerlord'),
    );
    for (const mod of mods()) for (const m of mod.modules) expect(moduleIds.has(m.id)).toBe(true);
  });

  it('covers every provenance and link state the badges render', () => {
    const provs = new Set(mods().flatMap((m) => m.modules.map((x) => x.prov)));
    expect(provs).toContain('Auto');
    expect(provs).toContain('Manual');
    expect(provs).toContain('Pending');
  });

  it('persists mod mutations for the session', () => {
    const before = mods();
    const target = before[0];
    resolveDemoRequest(`/api/v1/user/mods/${target.modId}/rename`, {
      method: 'POST',
      body: JSON.stringify({ name: 'Renamed In Demo' }),
    });
    expect(mods().find((m) => m.modId === target.modId)?.name).toBe('Renamed In Demo');

    resolveDemoRequest(`/api/v1/user/mods/${target.modId}`, { method: 'DELETE' });
    expect(mods().some((m) => m.modId === target.modId)).toBe(false);
    expect(mods()).toHaveLength(before.length - 1);
  });

  it('offers every other mod as a merge target, never itself', () => {
    const list = mods();
    const targets = get<Array<{ modId: string }>>(
      `/api/v1/user/mods/${list[0].modId}/merge-targets`,
    );
    expect(targets.map((t) => t.modId)).not.toContain(list[0].modId);
    expect(targets).toHaveLength(list.length - 1);
  });

  it('issues an API key secret once, then lists only its prefix', () => {
    const created = resolveDemoRequest('/api/v1/user/api-keys', {
      method: 'POST',
      body: JSON.stringify({ name: 'Probe key' }),
    }).value as { id: string; key: string; name: string };
    expect(created.key).toBeTruthy();

    const listed =
      get<Array<{ id: string; name: string; keyPrefix: string }>>('/api/v1/user/api-keys');
    const row = listed.find((k) => k.id === created.id);
    expect(row?.name).toBe('Probe key');
    // The secret is not retrievable after creation.
    expect(JSON.stringify(row)).not.toContain(created.key);

    resolveDemoRequest(`/api/v1/user/api-keys/${created.id}`, { method: 'DELETE' });
    expect(get<unknown[]>('/api/v1/user/api-keys').length).toBe(listed.length - 1);
  });

  it('shows a healthy and an auto-disabled webhook, with deliveries for each state', () => {
    const subs = get<
      Array<{ subscriptionId: string; enabled: boolean; consecutiveFailures: number }>
    >('/api/v1/webhook-subscriptions');
    expect(subs.some((s) => s.enabled && s.consecutiveFailures === 0)).toBe(true);
    const dead = subs.find((s) => !s.enabled);
    expect(dead?.consecutiveFailures).toBeGreaterThan(0);

    const statuses = new Set(
      subs.flatMap((s) =>
        get<Array<{ status: string }>>(
          `/api/v1/webhook-subscriptions/${s.subscriptionId}/deliveries`,
        ).map((d) => d.status),
      ),
    );
    expect(statuses).toContain('Sent');
    expect(statuses).toContain('Pending');
    expect(statuses).toContain('Dead');
  });

  it('clears the failure streak when a webhook is re-enabled, as the server does', () => {
    const dead = get<Array<{ subscriptionId: string; enabled: boolean }>>(
      '/api/v1/webhook-subscriptions',
    ).find((s) => !s.enabled)!;
    resolveDemoRequest(`/api/v1/webhook-subscriptions/${dead.subscriptionId}`, {
      method: 'PUT',
      body: JSON.stringify({ enabled: true }),
    });
    const after = get<
      Array<{ subscriptionId: string; enabled: boolean; consecutiveFailures: number }>
    >('/api/v1/webhook-subscriptions').find((s) => s.subscriptionId === dead.subscriptionId);
    expect(after?.enabled).toBe(true);
    expect(after?.consecutiveFailures).toBe(0);
  });

  it('persists notification preference changes', () => {
    const before = get<{ preferences: Array<{ type: string; email: boolean; discord: boolean }> }>(
      '/api/v1/user/notifications/preferences',
    );
    expect(before.preferences.length).toBeGreaterThan(1);
    const flipped = before.preferences.map((p) => ({ ...p, email: !p.email }));
    resolveDemoRequest('/api/v1/user/notifications/preferences', {
      method: 'PUT',
      body: JSON.stringify({ preferences: flipped, discordMode: 'Webhook' }),
    });
    const after = get<{ preferences: typeof flipped; discordMode: string }>(
      '/api/v1/user/notifications/preferences',
    );
    expect(after.discordMode).toBe('Webhook');
    expect(after.preferences.map((p) => p.email)).toEqual(flipped.map((p) => p.email));
  });

  it('reports the same linked identities as the demo profile', () => {
    const integrations = get<Array<{ type: string; externalId: string }>>(
      '/api/v1/user/integrations',
    );
    const profile = makeDemoProfile();
    const byType = new Map(integrations.map((i) => [i.type, i.externalId]));
    expect(byType.get('NexusMods')).toBe(profile.nexusModsUserId);
    expect(byType.get('GitHub')).toBe(profile.gitHubUserId);
    expect(byType.get('Discord')).toBe(profile.discordUserId);
    expect(byType.has('Steam')).toBe(false);
  });

  // Discord and GOG are identity-only integrations, so detaching them releases no listings.
  it('releases nothing when detaching an identity-only integration', () => {
    const listingCount = () =>
      mods().reduce((n, m) => n + m.sources.filter((s) => s.provider === 'NexusModsMod').length, 0);
    const before = listingCount();
    expect(before).toBeGreaterThan(0);

    expect(get<unknown[]>('/api/v1/user/integrations/Discord/detach-preview')).toEqual([]);
    resolveDemoRequest('/api/v1/user/integrations/Discord/detach', { method: 'POST' });
    expect(listingCount()).toBe(before);

    // Later tests share this session state and rely on the mod sources staying intact.
    expect(get<unknown[]>('/api/v1/user/integrations/NexusMods/detach-preview').length).toBe(
      before,
    );
  });

  // Quartz job actions and user-to-module links are addressed by query params (`job-id`, `user-id`,
  // `module-id`), not a request body.
  it('pauses a Quartz job addressed by the job-id query param', () => {
    const jobs = () => get<Array<{ jobId: string; state: string }>>('/api/v1/quartz/Jobs');
    const target = jobs().find((j) => j.state !== 'Paused')!;

    resolveDemoRequest(`/api/v1/quartz/Jobs/Pause?job-id=${encodeURIComponent(target.jobId)}`, {
      method: 'POST',
    });
    expect(jobs().find((j) => j.jobId === target.jobId)?.state).toBe('Paused');

    resolveDemoRequest(`/api/v1/quartz/Jobs/Resume?job-id=${encodeURIComponent(target.jobId)}`, {
      method: 'POST',
    });
    expect(jobs().find((j) => j.jobId === target.jobId)?.state).toBe('Idle');
  });

  it('records manual links from the shape each family really sends', () => {
    interface LinkRow {
      type: string;
      from: string;
      to: string;
    }
    const links = () =>
      get<{ items: LinkRow[] }>('/api/v1/link-manager/paginated?page-size=500').items;

    // Mod to Module: a body keyed by providerModId + moduleId.
    resolveDemoRequest('/api/v1/mod-to-module', {
      method: 'POST',
      body: JSON.stringify({
        provider: 'NexusModsMod',
        providerModId: '2006',
        moduleId: 'Bannerlord.Harmony',
      }),
    });
    expect(links()).toContainEqual(
      expect.objectContaining({ type: 'ModModule', from: '2006', to: 'Bannerlord.Harmony' }),
    );

    // User to Module: query params only, no body.
    resolveDemoRequest(
      '/api/v1/nexus-mods-user-to-module?user-integration-type=None&user-id=31179975&module-id=Bannerlord.ButterLib',
      { method: 'POST' },
    );
    expect(links()).toContainEqual(
      expect.objectContaining({
        type: 'UserModule',
        from: '31179975',
        to: 'Bannerlord.ButterLib',
      }),
    );

    // Removal matches the row just created.
    const before = links().length;
    resolveDemoRequest(
      '/api/v1/nexus-mods-user-to-module?user-integration-type=None&user-id=31179975&module-id=Bannerlord.ButterLib',
      { method: 'DELETE' },
    );
    expect(links()).toHaveLength(before - 1);
  });

  it('serves the Tools screens and the release markers', () => {
    expect(
      get<{ items: unknown[] }>('/api/v1/mod-to-module/exposed-paginated').items.length,
    ).toBeGreaterThan(0);
    expect(
      get<{ items: unknown[] }>('/api/v1/user/mods/distributed-by-others').items.length,
    ).toBeGreaterThan(0);
    const releases = get<Array<{ moduleId: string; moduleVersion: string; uploadedAt: string }>>(
      '/api/v1/mods/releases?module-id=Bannerlord.Harmony',
    );
    expect(releases.length).toBeGreaterThan(1);
    expect(releases.every((r) => r.moduleId === 'Bannerlord.Harmony')).toBe(true);
    expect(releases.map((r) => r.uploadedAt)).toEqual(
      [...releases.map((r) => r.uploadedAt)].sort(),
    );
  });
});

// The activity screen fetches these stats directly from staticstats.nexusmods.com, bypassing the
// resolver; these tests pin the payload contract it decodes.
describe('demo NexusMods download stats', () => {
  it('is deterministic for a given mod, and different between mods', () => {
    const a = modStats(1, 2006);
    const b = modStats(1, 2006);
    const c = modStats(1, 2018);
    expect(a.total_downloads).toBe(b.total_downloads);
    expect(a.mod_daily_counts).toEqual(b.mod_daily_counts);
    expect(a.total_downloads).not.toBe(c.total_downloads);
  });

  it('totals match the daily series, and uniques are cumulative', () => {
    const s = modStats(1, 2006);
    const daily = Object.values(s.mod_daily_counts);
    expect(daily.length).toBeGreaterThan(300);
    expect(daily.every((v) => v > 0)).toBe(true);
    expect(s.total_downloads).toBe(daily.reduce((a, v) => a + v, 0));

    const monthly = Object.entries(s.mod_monthly_unique_downloads).sort(([x], [y]) =>
      x.localeCompare(y),
    );
    expect(monthly.length).toBeGreaterThan(1);
    // Cumulative, never decreasing; the client converts this to per-month deltas.
    for (let i = 1; i < monthly.length; i++)
      expect(monthly[i][1]).toBeGreaterThanOrEqual(monthly[i - 1][1]);
    // Keyed on the first of the month, matching the chart's axis.
    expect(monthly.every(([k]) => k.endsWith('-01'))).toBe(true);
    expect(Object.values(s.mod_page_views).reduce((a, v) => a + v, 0)).toBeGreaterThan(
      s.total_downloads,
    );
  });
});

// Statistics derive from the same seeded reports as the crash grid.
describe('demo statistics', () => {
  const get = <T>(path: string): T => resolveDemoRequest(path, { method: 'GET' }).value as T;
  const allReports = () =>
    (
      resolveDemoRequest('/api/v1/crash-reports/paginated?page-size=500', { method: 'GET' })
        .value as Paged
    ).items;

  it('top exceptions total and percentages agree with the report list', () => {
    const m = get<{
      total: number;
      items: Array<{ type: string; count: number; percentage: number }>;
    }>('/api/v1/statistics/top-exceptions');
    const reports = allReports();
    expect(m.total).toBe(reports.length);
    expect(m.items.reduce((a, x) => a + x.count, 0)).toBe(reports.length);
    expect(m.items.reduce((a, x) => a + x.percentage, 0)).toBeCloseTo(100, 6);
    // Descending by count.
    expect(m.items.map((x) => x.count)).toEqual(
      [...m.items.map((x) => x.count)].sort((a, b) => b - a),
    );
    for (const item of m.items) {
      expect(item.count).toBe(reports.filter((r) => r.exceptionType === item.type).length);
    }
  });

  it('narrows top exceptions by the days window', () => {
    const all = get<{ total: number }>('/api/v1/statistics/top-exceptions').total;
    // A window shorter than any seeded report's age must exclude everything.
    expect(get<{ total: number }>('/api/v1/statistics/top-exceptions?days=0').total).toBe(0);
    expect(get<{ total: number }>('/api/v1/statistics/top-exceptions?days=3650').total).toBe(all);
  });

  it('gives the three range presets genuinely different answers', () => {
    const totalFor = (q: string) =>
      get<{ total: number }>(`/api/v1/statistics/top-exceptions${q}`).total;
    const d30 = totalFor('?days=30');
    const d90 = totalFor('?days=90');
    const all = totalFor('');
    expect(d30).toBeGreaterThan(0);
    expect(d90).toBeGreaterThan(d30);
    expect(all).toBeGreaterThan(d90);
  });

  it('has an exception type that only exists outside the 90-day window', () => {
    const types = (q: string) =>
      new Set(
        get<{ items: Array<{ type: string }> }>(`/api/v1/statistics/top-exceptions${q}`).items.map(
          (x) => x.type,
        ),
      );
    const recent = types('?days=90');
    const ever = types('');
    const onlyOld = [...ever].filter((t) => !recent.has(t));
    expect(onlyOld.length).toBeGreaterThan(0);
  });

  it('scores involved modules per game version, as a 0..1 stability rate', () => {
    const m = get<
      Array<{
        gameVersion: string;
        modules: Array<{
          moduleId: string;
          versions: Array<{
            version: string;
            scores: Array<{ score: number; countStable: number; countUnstable: number }>;
          }>;
        }>;
      }>
    >('/api/v1/statistics/involved-modules?module-ids=Bannerlord.Harmony');
    expect(m.length).toBeGreaterThan(0);
    expect(m.map((g) => g.gameVersion)).toEqual([...m.map((g) => g.gameVersion)].sort());
    for (const gv of m) {
      expect(gv.modules.every((mod) => mod.moduleId === 'Bannerlord.Harmony')).toBe(true);
      for (const mod of gv.modules)
        for (const ver of mod.versions)
          for (const s of ver.scores) {
            expect(s.score).toBeGreaterThanOrEqual(0);
            expect(s.score).toBeLessThanOrEqual(1);
            expect(s.countStable + s.countUnstable).toBeGreaterThan(0);
          }
    }
  });

  it('buckets crash counts by day and by month', () => {
    const range = 'from=2000-01-01&to=2099-01-01&mod-provider-type=NexusModsMod';
    const days = get<Array<{ date: string; count: number }>>(
      `/api/v1/statistics/crash-reports-per-day?${range}&module-ids=Bannerlord.Harmony`,
    );
    expect(days.length).toBeGreaterThan(0);
    expect(days.every((r) => /^\d{4}-\d{2}-\d{2}$/.test(r.date))).toBe(true);
    expect(days.map((r) => r.date)).toEqual([...days.map((r) => r.date)].sort());

    const months = get<Array<{ date: string }>>(
      `/api/v1/statistics/crash-reports-per-month?${range}`,
    );
    // Month buckets are keyed on the first of the month, matching the chart's axis.
    expect(months.every((r) => r.date.endsWith('-01'))).toBe(true);
  });

  it('honours the date range rather than ignoring it', () => {
    const wide = get<Array<{ count: number }>>(
      '/api/v1/statistics/crash-reports-per-day?from=2000-01-01&to=2099-01-01&mod-provider-type=NexusModsMod',
    ).reduce((a, r) => a + r.count, 0);
    const none = get<Array<unknown>>(
      '/api/v1/statistics/crash-reports-per-day?from=1990-01-01&to=1990-12-31&mod-provider-type=NexusModsMod',
    );
    expect(wide).toBeGreaterThan(0);
    expect(none).toHaveLength(0);
  });
});

describe('demo autocomplete fidelity', () => {
  const get = <T>(path: string): T => resolveDemoRequest(path, { method: 'GET' }).value as T;

  it('serves game versions, which the crash filters and Involved Mods both request', () => {
    const all = get<string[]>('/api/v1/autocomplete/game-versions?game-version=v1');
    expect(all.length).toBeGreaterThan(1);
    expect(all).toEqual([...all].sort());
  });

  it('returns nothing under two characters, as the server does', () => {
    expect(get<string[]>('/api/v1/autocomplete/module-ids?module-id=B')).toEqual([]);
    expect(get<string[]>('/api/v1/autocomplete/game-versions?game-version=v')).toEqual([]);
  });

  it('scopes version suggestions to the requested module and strips the pair prefix', () => {
    const scoped = get<string[]>(
      '/api/v1/autocomplete/module-versions?module-version=&module-id=Bannerlord.Harmony',
    );
    expect(scoped.length).toBeGreaterThan(0);
    // Bare versions, not "id@version" pairs; the server strips the matched prefix.
    expect(scoped.every((v) => !v.includes('@'))).toBe(true);
    const reports = get<Paged>('/api/v1/crash-reports/paginated?page-size=500').items as Array<
      Report & { moduleIdToVersion: Array<{ moduleId: string; version: string }> }
    >;
    const real = new Set(
      reports.flatMap((r) =>
        r.moduleIdToVersion
          .filter((m) => m.moduleId === 'Bannerlord.Harmony')
          .map((m) => m.version),
      ),
    );
    expect(scoped.every((v) => real.has(v))).toBe(true);
  });

  it('does not offer another module’s versions once scoped', () => {
    const unscoped = get<string[]>('/api/v1/autocomplete/module-versions?module-version=2.');
    const scoped = get<string[]>(
      '/api/v1/autocomplete/module-versions?module-version=2.&module-id=Bannerlord.Harmony',
    );
    expect(unscoped.length).toBeGreaterThan(scoped.length);
  });
});
