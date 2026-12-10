import { useQuery } from '@tanstack/react-query';
import {
  useStatisticsTopExceptions,
  useStatisticsInvolvedModules,
  statisticsCrashReportsPerDay,
  statisticsCrashReportsPerMonth,
} from '@/api/generated/statistics/statistics';
import type { TopExceptionsModel } from '@/api/generated/model/topExceptionsModel';
import type { StatisticsInvolvedModuleScoresForGameVersionModel } from '@/api/generated/model/statisticsInvolvedModuleScoresForGameVersionModel';
import type { StatisticsCrashReportsPerDateModel } from '@/api/generated/model/statisticsCrashReportsPerDateModel';
import { modsReleases } from '@/api/generated/mods/mods';
import type { ModReleaseModel } from '@/api/generated/model/modReleaseModel';
import { ModProviderType } from '@/api/generated/model/modProviderType';
import { unwrap } from '@/api/http';
import { getToken, isDemo } from '@/lib/auth/token';
import type { LineSeries } from '@/components/app/charts/LineChart';

/** Shared palette for statistics series; last swatch is reserved for "Other". */
export const STAT_COLORS = ['#b0a069', '#4a6fa5', '#7a9e7e', '#a5704a', '#8b6fa5', '#b9b5a8'];

export type ExceptionRange = '30d' | '90d' | 'all';

interface ExceptionDistribution {
  total: number;
  /** [exception type, percentage, count]; a tail bucket is folded into 'Other'. */
  rows: [string, number, number][];
}

const RANGE_DAYS: Record<ExceptionRange, number | undefined> = {
  '30d': 30,
  '90d': 90,
  all: undefined,
};
const TOP_N = 5;

export function useTopExceptions(range: ExceptionRange) {
  // All-time must OMIT `days` (not pass null): the generated client serializes null as the
  // literal "days=null", which the backend's int? binder rejects with a 400.
  const query = useStatisticsTopExceptions(
    { days: RANGE_DAYS[range] },
    { query: { placeholderData: (prev) => prev } },
  );
  const model = query.data ? unwrap<TopExceptionsModel | null>(query.data) : null;

  const items = (model?.items ?? []).map((x) => ({
    type: x.type,
    count: Number(x.count),
    pct: Number(x.percentage),
  }));
  const top = items.slice(0, TOP_N);
  const tail = items.slice(TOP_N);
  const rows: [string, number, number][] = top.map((x) => [
    x.type,
    Math.round(x.pct * 10) / 10,
    x.count,
  ]);
  if (tail.length > 0) {
    const count = tail.reduce((acc, x) => acc + x.count, 0);
    const pct = tail.reduce((acc, x) => acc + x.pct, 0);
    rows.push(['Other', Math.round(pct * 10) / 10, count]);
  }

  return {
    query,
    distribution: { total: Number(model?.total ?? 0), rows } satisfies ExceptionDistribution,
  };
}

interface InvolvedModsData {
  /** X axis: each selected module's versions laid end to end (natural-sorted). */
  xLabels: string[];
  /** One line per (game version, module id) pair; non-null only on that module's x-segment. */
  series: LineSeries[];
}

// With no game version pinned, every game version in the response is charted: one line per
// (game version, module id) pair against a shared module-version x-axis.
export function useInvolvedMods(gameVersions: string[], moduleIds: string[]) {
  const enabled = moduleIds.length > 0;
  const query = useStatisticsInvolvedModules(
    { 'game-versions': gameVersions, 'module-ids': moduleIds },
    { query: { enabled, placeholderData: (prev) => prev } },
  );
  const model =
    enabled && query.data
      ? (unwrap<StatisticsInvolvedModuleScoresForGameVersionModel[] | null>(query.data) ?? [])
      : [];

  const effectiveGameVersions =
    gameVersions.length > 0 ? gameVersions : model.map((x) => x.gameVersion);

  const versionsByModule = new Map<string, string[]>();
  for (const gv of model)
    for (const mod of gv.modules) {
      const list = versionsByModule.get(mod.moduleId) ?? [];
      for (const v of mod.versions) if (!list.includes(v.version)) list.push(v.version);
      versionsByModule.set(mod.moduleId, list);
    }
  for (const list of versionsByModule.values())
    list.sort((a, b) => a.localeCompare(b, undefined, { numeric: true }));

  const effectiveModIds = moduleIds.filter((id) => versionsByModule.has(id));
  const xLabels = effectiveModIds.flatMap((id) => versionsByModule.get(id)!);

  // Backend Score is already the stability rate (0..1); scaled to a percentage here.
  const scoreLookup = new Map<string, number>();
  for (const gv of model)
    for (const mod of gv.modules)
      for (const ver of mod.versions)
        for (const s of ver.scores)
          scoreLookup.set(
            `${gv.gameVersion}|${mod.moduleId}|${ver.version}`,
            Number(s.score) * 100,
          );

  const series: LineSeries[] = [];
  for (const modId of effectiveModIds) {
    for (const gv of effectiveGameVersions) {
      const points = effectiveModIds.flatMap((segId) =>
        versionsByModule
          .get(segId)!
          .map((ver) =>
            segId === modId ? (scoreLookup.get(`${gv}|${modId}|${ver}`) ?? null) : null,
          ),
      );
      if (points.every((p) => p == null)) continue;
      series.push({
        label: `${gv} · ${modId}`,
        color: STAT_COLORS[series.length % STAT_COLORS.length],
        points,
      });
    }
  }

  return { query, data: { xLabels, series } satisfies InvolvedModsData };
}

export type ActivityGrain = 'daily' | 'monthly';

/** Parses "https://.../mods/1234" or a plain number into a Nexus Mods mod id. */
export function parseNexusModsModId(input: string): number | null {
  const trimmed = input.trim();
  if (/^\d+$/.test(trimmed)) return Number(trimmed);
  const match = /\/mods\/(\d+)/.exec(trimmed);
  return match ? Number(match[1]) : null;
}

// staticstats.nexusmods.com payload shape (external API, snake_case).
interface ModStatsRoot {
  total_downloads: number;
  mod_page_views: Record<string, number>;
  mod_daily_counts: Record<string, number>;
  mod_monthly_unique_downloads: Record<string, number>;
}

// Fetched client-side from the Nexus Mods statics host with no backend proxy; this bypasses
// apiFetch and the demo request resolver, so demo mode is special-cased here.
async function fetchModStats(gameId: number, modId: number): Promise<ModStatsRoot | null> {
  if ((import.meta.env.DEV || import.meta.env.VITE_ENABLE_DEMO === 'true') && isDemo(getToken())) {
    const { modStats } = await import('@/api/demo/userData');
    return modStats(gameId, modId);
  }
  const response = await fetch(
    `https://staticstats.nexusmods.com/mod_monthly_stats/${gameId}/${modId}.json`,
  );
  if (!response.ok) return null;
  return (await response.json()) as ModStatsRoot;
}

interface ActivityData {
  xLabels: string[];
  /** Raw ISO axis dates (daily: the day; monthly: the month's first day) for annotations. */
  dates: string[];
  downloads: number[];
  pageViews: number[];
  /** Per-period unique downloads, monthly only: the source exposes cumulative monthly totals. */
  uniqueDownloads: number[] | null;
  crashes: number[];
  dlTotal: number;
  pageViewsTotal: number;
  uniqueTotal: number | null;
  crTotal: number;
  /** Module version uploads on the provider (deduped per version, earliest upload date). */
  releases: { version: string; date: string }[];
}

function sumByMonth(rec: Record<string, number>): Record<string, number> {
  const out: Record<string, number> = {};
  for (const [date, v] of Object.entries(rec)) {
    const key = `${date.slice(0, 7)}-01`;
    out[key] = (out[key] ?? 0) + v;
  }
  return out;
}

// mod_monthly_unique_downloads is cumulative; convert to per-month deltas.
function monthlyUniqueDeltas(rec: Record<string, number>): Record<string, number> {
  const out: Record<string, number> = {};
  let prev = 0;
  for (const [date, v] of Object.entries(rec).sort(([a], [b]) => a.localeCompare(b))) {
    out[`${date.slice(0, 7)}-01`] = v - prev;
    prev = v;
  }
  return out;
}

function* daysBetween(from: string, to: string): Generator<string> {
  const cursor = new Date(`${from}T00:00:00Z`);
  const end = new Date(`${to}T00:00:00Z`);
  while (cursor <= end) {
    yield cursor.toISOString().slice(0, 10);
    cursor.setUTCDate(cursor.getUTCDate() + 1);
  }
}

function* monthsBetween(from: string, to: string): Generator<string> {
  const cursor = new Date(`${from.slice(0, 7)}-01T00:00:00Z`);
  const end = new Date(`${to.slice(0, 7)}-01T00:00:00Z`);
  while (cursor <= end) {
    yield cursor.toISOString().slice(0, 10);
    cursor.setUTCDate(1);
    cursor.setUTCMonth(cursor.getUTCMonth() + 1);
  }
}

const isDate = (value: string) => /^\d{4}-\d{2}-\d{2}$/.test(value);

export function useNexusModsActivity(args: {
  gameId: number;
  grain: ActivityGrain;
  modId: number | null;
  moduleId: string;
  from: string;
  to: string;
  linkedOnly: boolean;
}) {
  const { gameId, grain, modId, moduleId, from, to, linkedOnly } = args;
  const enabled =
    modId !== null && moduleId.trim() !== '' && isDate(from) && isDate(to) && from <= to;

  const query = useQuery({
    queryKey: ['nexusmods-activity', gameId, grain, modId, moduleId, from, to, linkedOnly],
    enabled,
    placeholderData: (prev) => prev,
    queryFn: async (): Promise<ActivityData> => {
      const crashCall =
        grain === 'daily' ? statisticsCrashReportsPerDay : statisticsCrashReportsPerMonth;
      const [stats, crashRes, releasesRes] = await Promise.all([
        fetchModStats(gameId, modId!),
        crashCall({
          from,
          to,
          'mod-provider-type': ModProviderType.NexusModsMod,
          // undefined (not null) omits the filter: the generated client serializes null as the
          // literal "mod-ids=null", which the backend treats as an id and matches nothing.
          'mod-ids': linkedOnly ? [String(modId)] : undefined,
          'module-ids': [moduleId.trim()],
        }),
        // Release markers are supplementary; a failure must not sink the whole chart.
        modsReleases({
          'mod-provider-type': ModProviderType.NexusModsMod,
          'mod-id': String(modId),
          'module-id': moduleId.trim(),
        }).catch(() => null),
      ]);
      const crashRows = unwrap<StatisticsCrashReportsPerDateModel[] | null>(crashRes) ?? [];

      // A module version can appear in several provider files; keep the earliest upload date.
      const releaseRows = releasesRes ? (unwrap<ModReleaseModel[] | null>(releasesRes) ?? []) : [];
      const earliestByVersion = new Map<string, string>();
      for (const row of releaseRows) {
        const version = String(row.moduleVersion);
        const date = String(row.uploadedAt).slice(0, 10);
        const prev = earliestByVersion.get(version);
        if (!prev || date < prev) earliestByVersion.set(version, date);
      }
      const releases = [...earliestByVersion]
        .map(([version, date]) => ({ version, date }))
        .sort((a, b) => a.date.localeCompare(b.date));

      // Crash rows are per (module version, game version); fold to per-date sums.
      const crashByDate = new Map<string, number>();
      for (const row of crashRows) {
        const key = grain === 'daily' ? String(row.date) : `${String(row.date).slice(0, 7)}-01`;
        crashByDate.set(key, (crashByDate.get(key) ?? 0) + Number(row.count));
      }

      const dailyCounts = stats?.mod_daily_counts ?? {};
      const pageViewsRec = stats?.mod_page_views ?? {};

      const isDaily = grain === 'daily';
      const downloadsByDate = isDaily ? dailyCounts : sumByMonth(dailyCounts);
      const pageViewsByDate = isDaily ? pageViewsRec : sumByMonth(pageViewsRec);
      const uniqueByDate = isDaily
        ? null
        : monthlyUniqueDeltas(stats?.mod_monthly_unique_downloads ?? {});

      const axis = [...(isDaily ? daysBetween(from, to) : monthsBetween(from, to))];

      const downloads = axis.map((d) => downloadsByDate[d] ?? 0);
      const pageViews = axis.map((d) => pageViewsByDate[d] ?? 0);
      const uniqueDownloads = uniqueByDate ? axis.map((d) => uniqueByDate[d] ?? 0) : null;
      const crashes = axis.map((d) => crashByDate.get(d) ?? 0);

      const sum = (xs: number[]) => xs.reduce((a, b) => a + b, 0);
      return {
        xLabels: axis.map((d) => (isDaily ? d.slice(5) : d.slice(0, 7))),
        dates: axis,
        downloads,
        pageViews,
        uniqueDownloads,
        crashes,
        dlTotal: sum(downloads),
        pageViewsTotal: sum(pageViews),
        uniqueTotal: uniqueDownloads ? sum(uniqueDownloads) : null,
        crTotal: sum(crashes),
        releases,
      };
    },
  });

  return { query, data: query.data ?? null, enabled };
}
