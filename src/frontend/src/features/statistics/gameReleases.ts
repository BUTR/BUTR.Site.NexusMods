// Dates are Steam depot branch timestamps (steamdb.info/app/261550/depots, `timeupdated` via
// api.steamcmd.net), within days of the patch release for TaleWorlds' per-version branches. The
// e1.x branches are archives recreated around the 1.0 launch, so their dates do not reflect the
// original early-access releases.

interface GameRelease {
  version: string;
  /** ISO yyyy-MM-dd (UTC). */
  date: string;
}

export const GAME_RELEASES: Record<number, GameRelease[]> = {
  // 1 = Mount & Blade II: Bannerlord (see TENANTS in lib/tenant.ts)
  1: [
    { version: 'e1.9.0', date: '2022-10-21' },
    { version: 'e1.7.1', date: '2022-10-25' },
    { version: 'e1.7.2', date: '2022-10-25' },
    { version: 'e1.8.1', date: '2022-10-25' },
    { version: 'v1.0.0', date: '2022-11-08' },
    { version: 'v1.0.1', date: '2022-11-30' },
    { version: 'v1.0.2', date: '2022-12-23' },
    { version: 'v1.0.3', date: '2023-01-18' },
    { version: 'v1.1.0', date: '2023-03-01' },
    { version: 'v1.1.1', date: '2023-03-11' },
    { version: 'v1.1.2', date: '2023-03-21' },
    { version: 'e1.7.0', date: '2023-04-13' },
    { version: 'v1.1.3', date: '2023-05-18' },
    { version: 'v1.1.4', date: '2023-05-18' },
    { version: 'v1.1.5', date: '2023-06-23' },
    { version: 'v1.1.6', date: '2023-09-18' },
    { version: 'v1.2.0', date: '2023-11-30' },
    { version: 'v1.2.7', date: '2023-12-14' },
    { version: 'v1.2.8', date: '2023-12-21' },
    { version: 'v1.2.9', date: '2024-04-26' },
    { version: 'v1.2.10', date: '2024-07-24' },
    { version: 'v1.2.11', date: '2024-08-09' },
    { version: 'v1.2.12', date: '2025-06-17' },
    { version: 'v1.3.4', date: '2025-11-26' },
    { version: 'v1.3.5', date: '2025-11-26' },
    { version: 'v1.3.6', date: '2025-11-27' },
    { version: 'v1.3.7', date: '2025-11-28' },
    { version: 'v1.3.8', date: '2025-12-01' },
    { version: 'v1.3.9', date: '2025-12-04' },
    { version: 'v1.3.10', date: '2025-12-10' },
    { version: 'v1.3.12', date: '2025-12-15' },
    { version: 'v1.3.11', date: '2025-12-19' },
    { version: 'v1.3.13', date: '2025-12-30' },
    { version: 'v1.3.14', date: '2026-02-03' },
    { version: 'v1.3.15', date: '2026-03-02' },
    { version: 'v1.4.5', date: '2026-06-02' },
    { version: 'v1.4.6', date: '2026-06-11' },
  ],
};
