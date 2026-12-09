export interface CrashReportRow {
  id: string;
  file: string;
  url: string;
  version: string; // crash report format version, e.g. "14"; not a module or game version
  runtime: string | null; // e.g. ".NET Core 6.0"; null if unknown
  fp: string; // fingerprint
  mv: string; // module version, e.g. v1.4.2
  exception: string; // exception type (short)
  message: string; // full exception text / stacktrace
  module: string; // top module
  game: string; // game version, e.g. v1.2.12
  date: string; // "2026-07-11 11:40" (UTC)
  status: string;
  fpStatus: string; // shared group-level resolution of the fingerprint (display string)
  comment: string;
  days: number; // age in days, used by relative filters
  fixedIn?: string; // e.g. "BUTR/Bannerlord.UIExtenderEx#214"
  /** Involved modules in order (index 0 is the top module), with versions where known. */
  involved: { id: string; version: string | null }[];
  /** Involved module id to its version, for the contextual Version column. */
  versions: Record<string, string>;
}

export interface CrashReportGroup {
  fp: string;
  exception: string;
  module: string;
  /** Version of `module`; empty where that module reported none. */
  moduleVersion: string;
  /** Game versions the group's reports came from, oldest first; usually one. */
  games: string[];
  count: number;
  latest: string;
  status: string; // shared group-level resolution (display string)
}
