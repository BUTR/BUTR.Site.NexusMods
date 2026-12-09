import type { CrashReportRow } from '@/features/crashReports/types';

// Sieve grammar (BUTR.Site.NexusMods.Querying): filter names are the PascalCase C# property
// names of the projected model.

type SieveOp =
  | '=='
  | '!='
  | '>'
  | '>='
  | '<'
  | '<='
  | '@=' // contains
  | '!@='
  | '_=' // starts with
  | '=_' // ends with
  | '==*' // case-insensitive variants
  | '@=*'
  | '_=*';

export interface SieveFilter {
  name: string;
  op: SieveOp;
  value: string;
}

function escapeSieveValue(value: string): string {
  return value.replace(/,/g, '\\,');
}

export function sieveFilters(terms: SieveFilter[]): string | null {
  if (terms.length === 0) return null;
  return terms.map((t) => `${t.name}${t.op}${escapeSieveValue(t.value)}`).join(',');
}

// Statuses arrive camelCase and are sent PascalCase; the backend deserializes case-insensitively.

const STATUS_PAIRS: ReadonlyArray<readonly [enumName: string, display: string]> = [
  ['New', 'New'],
  ['BeingLookedAt', 'Being Looked At'],
  ['NotMyFault', 'Not My Fault'],
  ['Known', 'Known Issue'],
  ['Duplicate', 'Duplicate'],
  ['CannotReproduce', 'Cannot Reproduce'],
  ['Fixed', 'Fixed'],
];

const statusDisplayByEnum = new Map(STATUS_PAIRS.map(([e, d]) => [e.toLowerCase(), d]));
const statusEnumByDisplay = new Map(STATUS_PAIRS.map(([e, d]) => [d, e]));

function statusToDisplay(backendStatus: string): string {
  return statusDisplayByEnum.get(backendStatus.toLowerCase()) ?? backendStatus;
}

export function statusFromDisplay(display: string): string {
  return statusEnumByDisplay.get(display) ?? display;
}

// Same casing rules as CrashReportStatus above.

const FP_STATUS_PAIRS: ReadonlyArray<readonly [enumName: string, display: string]> = [
  ['Unresolved', 'Unresolved'],
  ['NotMyFault', 'Not My Fault'],
  ['Known', 'Known Issue'],
  ['Duplicate', 'Duplicate'],
  ['CannotReproduce', 'Cannot Reproduce'],
  ['Fixed', 'Fixed'],
];

const fpStatusDisplayByEnum = new Map(FP_STATUS_PAIRS.map(([e, d]) => [e.toLowerCase(), d]));
const fpStatusEnumByDisplay = new Map(FP_STATUS_PAIRS.map(([e, d]) => [d, e]));

export function fpStatusToDisplay(backendStatus: string | null | undefined): string {
  // No fingerprint row (or a payload without the field) means Unresolved.
  if (!backendStatus) return 'Unresolved';
  return fpStatusDisplayByEnum.get(backendStatus.toLowerCase()) ?? backendStatus;
}

export function fpStatusFromDisplay(display: string): string {
  return fpStatusEnumByDisplay.get(display) ?? display;
}

// Structural mirror of UserCrashReportModel, independent of client regeneration.

interface UserCrashReportLike {
  id: string;
  version?: string | number;
  gameVersion: string;
  exceptionType: string;
  exception: string;
  createdAt: string;
  involvedModuleIds: string[];
  status: string;
  fingerprintStatus?: string;
  comment?: string | null;
  topModule?: string;
  moduleIdToVersion?: Array<{ moduleId: string; version?: string | null }>;
  fingerprint?: string;
  fixedIn?: string | null;
  url?: string;
  runtime?: string | null;
}

// The file name is the URL's last path segment (the CrashReportFileId), never the GUID id.
function fileNameFromUrl(url: string | undefined): string {
  if (!url) return '';
  const path = url.split(/[?#]/, 1)[0];
  return decodeURIComponent(path.split('/').filter(Boolean).pop() ?? '');
}

export function formatUtc(instant: string): string {
  const d = new Date(instant);
  if (Number.isNaN(d.getTime())) return instant;
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getUTCFullYear()}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())} ${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}`;
}

function daysSince(instant: string, now = Date.now()): number {
  const t = new Date(instant).getTime();
  if (Number.isNaN(t)) return 0;
  return Math.max(0, Math.floor((now - t) / 86_400_000));
}

// UI `exception` is the backend exception type; UI `message` is the backend `exception` text.
export function adaptCrashRow(m: UserCrashReportLike): CrashReportRow {
  return {
    id: m.id,
    file: fileNameFromUrl(m.url),
    url: m.url ?? '',
    version: m.version != null ? String(m.version) : '',
    runtime: m.runtime ?? null,
    fp: m.fingerprint ?? '',
    mv: m.moduleIdToVersion?.[0]?.version ?? '',
    exception: m.exceptionType,
    message: m.exception,
    module: m.topModule ?? m.involvedModuleIds[0] ?? '',
    game: m.gameVersion,
    date: formatUtc(m.createdAt),
    status: statusToDisplay(m.status),
    fpStatus: fpStatusToDisplay(m.fingerprintStatus ?? 'Unresolved'),
    comment: m.comment ?? '',
    days: daysSince(m.createdAt),
    fixedIn: m.fixedIn ?? undefined,
    involved: (m.moduleIdToVersion ?? []).map((x) => ({
      id: x.moduleId,
      version: x.version ?? null,
    })),
    versions: Object.fromEntries(
      (m.moduleIdToVersion ?? [])
        .filter((x) => x.version)
        .map((x) => [x.moduleId, x.version as string]),
    ),
  };
}

// The generated int64 fields are `number | string` unions; coerce.
interface PagingMetadataLike {
  currentPage: number | string;
  totalPages: number | string;
  pageSize: number | string;
  totalCount: number | string;
}

export function pagerFromMetadata(md: PagingMetadataLike | undefined): {
  page: number;
  pageCount: number;
  total: number;
} {
  return {
    page: Number(md?.currentPage ?? 1),
    pageCount: Math.max(1, Number(md?.totalPages ?? 1)),
    total: Number(md?.totalCount ?? 0),
  };
}
