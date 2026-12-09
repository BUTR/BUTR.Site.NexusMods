// Seed data for demo mode; shapes mirror UserCrashReportModel so the feature adapters run as-is.

export interface DemoReport {
  id: string;
  version: string;
  gameVersion: string;
  exceptionType: string;
  exception: string;
  createdAt: string;
  topModule: string;
  involvedModuleIds: string[];
  moduleIdToVersion: Array<{ moduleId: string; version: string }>;
  fingerprint: string;
  fixedIn: string | null;
  url: string;
  runtime: string | null;
  status: string; // PascalCase CrashReportStatus name (adapters match case-insensitively)
  /** Group-level CrashReportFingerprintStatus, independent of the report's own `status`. */
  fingerprintStatus: string;
  comment: string;
}

const dayMs = 86_400_000;
const daysAgo = (n: number) => new Date(Date.now() - n * dayMs).toISOString();

const MODULE_VERSIONS: Record<string, string> = {
  'Bannerlord.Harmony': '2.3.0.20',
  'Bannerlord.UIExtenderEx': '2.13.0',
  'Bannerlord.MBOptionScreen': '5.11.0',
  'Bannerlord.ButterLib': '2.9.18',
  'Bannerlord.ModuleLoader': '1.0.1.9',
  Native: 'v1.2.12',
};

function involved(ids: string[]): DemoReport['moduleIdToVersion'] {
  return ids.map((id) => ({ moduleId: id, version: MODULE_VERSIONS[id] ?? 'v1.0.0' }));
}

// Game version is not part of the fingerprint hash, so one group can span several builds.
const GAME_BUILDS = ['v1.2.9', 'v1.2.11', 'v1.2.12'] as const;
const BUILD_WINDOW_DAYS = 45;

interface Spec {
  fp: string;
  exceptionType: string;
  exception: string;
  topModule: string;
  involved: string[];
  /** Group-level resolution; omitted means Unresolved. */
  fpStatus?: string;
  reports: Array<{ daysAgo: number; status: string; comment?: string; fixedIn?: string }>;
}

const SPECS: Spec[] = [
  {
    fp: 'a1b2c3d4',
    exceptionType: 'System.NullReferenceException',
    exception:
      'System.NullReferenceException: Object reference not set to an instance of an object.\n   at Bannerlord.Harmony.SubModule.OnGameStart(Game game, IGameStarter starter)\n   at TaleWorlds.MountAndBlade.Module.StartGame(...)',
    topModule: 'Bannerlord.Harmony',
    involved: ['Bannerlord.Harmony', 'Bannerlord.ButterLib', 'Native'],
    fpStatus: 'Known',
    reports: [
      { daysAgo: 1, status: 'New' },
      { daysAgo: 2, status: 'New' },
      { daysAgo: 4, status: 'BeingLookedAt', comment: 'Reproduced on 1.2.12, investigating.' },
      // Older reports keep this group spanning all three game builds.
      { daysAgo: 52, status: 'Known', comment: 'Same stack on 1.2.11.' },
      { daysAgo: 140, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.Harmony#88' },
    ],
  },
  {
    fp: 'e5f6a7b8',
    exceptionType: 'System.InvalidOperationException',
    exception:
      'System.InvalidOperationException: Collection was modified; enumeration operation may not execute.\n   at Bannerlord.UIExtenderEx.ViewModelPatch.Apply(...)',
    topModule: 'Bannerlord.UIExtenderEx',
    involved: ['Bannerlord.UIExtenderEx', 'Bannerlord.MBOptionScreen'],
    fpStatus: 'Known',
    reports: [
      { daysAgo: 3, status: 'New' },
      { daysAgo: 9, status: 'Known', comment: 'Tracked upstream in UIExtenderEx#142.' },
      { daysAgo: 63, status: 'Known' },
    ],
  },
  {
    fp: 'c9d0e1f2',
    exceptionType: 'System.ArgumentOutOfRangeException',
    exception:
      'System.ArgumentOutOfRangeException: Index was out of range. Must be non-negative and less than the size of the collection. (Parameter "index")\n   at Bannerlord.MBOptionScreen.Settings.SettingsBuilder.Build(...)',
    topModule: 'Bannerlord.MBOptionScreen',
    involved: ['Bannerlord.MBOptionScreen'],
    fpStatus: 'NotMyFault',
    reports: [
      { daysAgo: 6, status: 'NotMyFault', comment: 'Caused by a third-party settings mod.' },
      { daysAgo: 12, status: 'Duplicate' },
    ],
  },
  {
    fp: '3a4b5c6d',
    exceptionType: 'System.IndexOutOfRangeException',
    exception:
      'System.IndexOutOfRangeException: Index was outside the bounds of the array.\n   at Bannerlord.ButterLib.Common.Extensions.CollectionExtensions.GetRandomElement(...)',
    topModule: 'Bannerlord.ButterLib',
    involved: ['Bannerlord.ButterLib', 'Native'],
    fpStatus: 'Fixed',
    reports: [
      { daysAgo: 5, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.ButterLib#231' },
      { daysAgo: 20, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.ButterLib#231' },
      { daysAgo: 96, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.ButterLib#231' },
    ],
  },
  {
    fp: '7e8f9a0b',
    exceptionType: 'System.MissingMethodException',
    exception:
      'System.MissingMethodException: Method not found: TaleWorlds.CampaignSystem.Hero.get_MapFaction().\n   at Bannerlord.ModuleLoader.Bootstrap.Resolve(...)',
    topModule: 'Bannerlord.ModuleLoader',
    involved: ['Bannerlord.ModuleLoader', 'Native'],
    fpStatus: 'CannotReproduce',
    reports: [
      { daysAgo: 0, status: 'New' },
      { daysAgo: 8, status: 'CannotReproduce', comment: 'Anonymous report, no repro steps.' },
    ],
  },
  {
    fp: 'f1e2d3c4',
    exceptionType: 'System.TypeInitializationException',
    exception:
      "System.TypeInitializationException: The type initializer for 'Bannerlord.Harmony.HarmonyInitializer' threw an exception.",
    topModule: 'Bannerlord.Harmony',
    involved: ['Bannerlord.Harmony'],
    reports: [{ daysAgo: 27, status: 'New' }],
  },
  {
    fp: 'b7c8d9e0',
    exceptionType: 'System.IO.FileNotFoundException',
    exception:
      "System.IO.FileNotFoundException: Could not load file or assembly 'Bannerlord.ButterLib, Version=2.9.0.0'.\n   at Bannerlord.MBOptionScreen.SubModule.OnSubModuleLoad()",
    topModule: 'Bannerlord.MBOptionScreen',
    involved: ['Bannerlord.MBOptionScreen', 'Bannerlord.ButterLib'],
    fpStatus: 'Fixed',
    // Every report is older than 90 days; only the "all time" range includes this group.
    reports: [
      { daysAgo: 110, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.MBOptionScreen#310' },
      { daysAgo: 160, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.MBOptionScreen#310' },
      { daysAgo: 200, status: 'Fixed', fixedIn: 'BUTR/Bannerlord.MBOptionScreen#310' },
    ],
  },
];

let seq = 1;
function makeId(): string {
  // Deterministic pseudo-GUID so ids are stable within a session.
  const n = (seq++).toString(16).padStart(12, '0');
  return `00000000-0000-4000-8000-${n}`;
}

export function seedReports(): DemoReport[] {
  const out: DemoReport[] = [];
  for (const s of SPECS) {
    for (const r of s.reports) {
      const iv = involved(s.involved);
      const fileId = makeId().slice(-8).toUpperCase();
      out.push({
        id: makeId(),
        version: '15',
        // Older reports map to older builds (newest for the current window, one back per window).
        gameVersion:
          GAME_BUILDS[
            Math.max(0, GAME_BUILDS.length - 1 - Math.floor(r.daysAgo / BUILD_WINDOW_DAYS))
          ],
        exceptionType: s.exceptionType,
        exception: s.exception,
        createdAt: daysAgo(r.daysAgo),
        topModule: s.topModule,
        involvedModuleIds: s.involved,
        moduleIdToVersion: iv,
        fingerprint: s.fp,
        fixedIn: r.fixedIn ?? null,
        url: `https://report.butr.link/${fileId}`,
        runtime: '.NET 6.0.36',
        status: r.status,
        fingerprintStatus: s.fpStatus ?? 'Unresolved',
        comment: r.comment ?? '',
      });
    }
  }
  return out;
}

// Reports only use the current version; earlier releases feed the activity chart's release markers.
export const MODULE_VERSIONS_BY_ID: Record<string, string[]> = {
  'Bannerlord.Harmony': ['2.2.2.0', '2.3.0.16', '2.3.0.20'],
  'Bannerlord.UIExtenderEx': ['2.11.0', '2.12.1', '2.13.0'],
  'Bannerlord.MBOptionScreen': ['5.9.1', '5.10.2', '5.11.0'],
  'Bannerlord.ButterLib': ['2.9.14', '2.9.17', '2.9.18'],
  'Bannerlord.ModuleLoader': ['1.0.1.7', '1.0.1.9'],
};

export const MODULE_IDS = Object.keys(MODULE_VERSIONS);
export const MODULE_VERSION_VALUES = [...new Set(Object.values(MODULE_VERSIONS))];
export const GAME_VERSIONS: string[] = [...GAME_BUILDS];
export const EXCEPTION_TYPES = [...new Set(SPECS.map((s) => s.exceptionType))];

// Mod-name autocomplete, the `ModPairs` filter and the Profile mod list all derive from this.
export const MOD_LISTINGS: Array<{
  name: string;
  provider: string;
  providerModId: string;
  modules: string[];
}> = [
  {
    name: 'Harmony',
    provider: 'NexusModsMod',
    providerModId: '2006',
    modules: ['Bannerlord.Harmony'],
  },
  {
    name: 'UIExtenderEx',
    provider: 'NexusModsMod',
    providerModId: '2102',
    modules: ['Bannerlord.UIExtenderEx'],
  },
  {
    name: 'Mod Configuration Menu',
    provider: 'NexusModsMod',
    providerModId: '612',
    modules: ['Bannerlord.MBOptionScreen'],
  },
  {
    name: 'ButterLib',
    provider: 'NexusModsMod',
    providerModId: '2018',
    modules: ['Bannerlord.ButterLib'],
  },
];

/** The "{provider}_{providerModId}" pair exchanged by the Mod filter and autocomplete. */
const modPairOf = (l: { provider: string; providerModId: string }) =>
  `${l.provider}_${l.providerModId}`;

export const MOD_NAMES: Array<{ name: string; provider: string; modPair: string }> =
  MOD_LISTINGS.map((l) => ({ name: l.name, provider: l.provider, modPair: modPairOf(l) }));

/** Modules reachable from a mod pair, for resolving the `ModPairs` filter against a report. */
export const MODULES_BY_MOD_PAIR: Record<string, string[]> = Object.fromEntries(
  MOD_LISTINGS.map((l) => [modPairOf(l), l.modules]),
);
