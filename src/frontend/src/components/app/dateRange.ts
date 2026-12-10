/**
 * UTC date model behind DateRangeMenu, kept separate so query builders can resolve a filter without
 * importing the picker. Everything is anchored to UTC midnight so bounds match the days shown.
 */

const DAY_MS = 86_400_000;

const MONTH_NAMES = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
];

/** Monday-first (ISO 8601); the grid columns follow this order. */
export const WEEKDAY_INITIALS = ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su'];
export const WEEKDAY_NAMES = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
];

/**
 * Either a relative `preset` or an explicit UTC range. Persisted verbatim in saved-view payloads,
 * so fields must stay optional and additive.
 */
export interface DateFilter {
  /** Days back from the start of the current UTC day; 0 is today. Ignored with `from`/`to`. */
  preset?: number;
  /** Inclusive UTC day, `yyyy-mm-dd`; either end may stand alone for an open-ended range. */
  from?: string;
  to?: string;
  /** Optional `HH:mm` UTC time narrowing each end; defaults to the start and end of the day. */
  fromTime?: string;
  toTime?: string;
  /** Display string for the toolbar button and the filter pill. */
  label: string;
}

/** The instants a filter resolves to; absent ends are open. */
interface DateBounds {
  from?: string;
  to?: string;
}

/** `days` is a cutoff counted back from the start of the current UTC day, matching the built-in
 *  "Last 7 days" saved view. */
export const DATE_PRESETS: ReadonlyArray<{ days: number; label: string }> = [
  { days: 0, label: 'Today' },
  { days: 7, label: 'Last 7 days' },
  { days: 30, label: 'Last 30 days' },
  { days: 90, label: 'Last 90 days' },
];

const DAY_PATTERN = /^\d{4}-\d{2}-\d{2}$/;
const TIME_PATTERN = /^([01]\d|2[0-3]):([0-5]\d)$/;

/** `yyyy-mm-dd` of the UTC day an instant falls in. */
function utcDayKey(ms: number): string {
  return new Date(ms).toISOString().slice(0, 10);
}

function startOfUtcDay(now: number): number {
  return Math.floor(now / DAY_MS) * DAY_MS;
}

export function todayKey(now: number = Date.now()): string {
  return utcDayKey(startOfUtcDay(now));
}

/**
 * ISO instant at the start of the UTC day `days` ago. Quantized to the day because the value ends
 * up in a React Query key and must be stable across renders.
 */
export function daysAgoCutoffIso(days: number, now: number = Date.now()): string {
  return new Date(startOfUtcDay(now) - days * DAY_MS).toISOString();
}

/** True for a real calendar day; `2026-02-30` matches the pattern but is not a date. */
export function isValidDay(value: string): boolean {
  if (!DAY_PATTERN.test(value)) return false;
  const ms = Date.parse(`${value}T00:00:00.000Z`);
  return !Number.isNaN(ms) && utcDayKey(ms) === value;
}

export function isValidTime(value: string): boolean {
  return TIME_PATTERN.test(value);
}

export function addUtcDays(day: string, delta: number): string {
  return utcDayKey(Date.parse(`${day}T00:00:00.000Z`) + delta * DAY_MS);
}

/** A calendar month the picker can page to. `month` is zero-based, as in `Date.UTC`. */
export interface Month {
  year: number;
  month: number;
}

export function monthOf(day: string): Month {
  return { year: Number(day.slice(0, 4)), month: Number(day.slice(5, 7)) - 1 };
}

export function sameMonth(a: Month, b: Month): boolean {
  return a.year === b.year && a.month === b.month;
}

/** Signed month distance from `b` to `a`, for ordering comparisons. */
export function monthsFrom(a: Month, b: Month): number {
  return a.year * 12 + a.month - (b.year * 12 + b.month);
}

export function addUtcMonths({ year, month }: Month, delta: number): Month {
  const total = year * 12 + month + delta;
  return { year: Math.floor(total / 12), month: ((total % 12) + 12) % 12 };
}

export function monthLabel({ year, month }: Month): string {
  return `${MONTH_NAMES[month]} ${year}`;
}

export function firstOfMonth({ year, month }: Month): string {
  return `${String(year).padStart(4, '0')}-${String(month + 1).padStart(2, '0')}-01`;
}

export function lastDayOfMonth({ year, month }: Month): number {
  return new Date(Date.UTC(year, month + 1, 0)).getUTCDate();
}

/** Long-form day name for a cell's accessible label, e.g. "Saturday, 18 July 2026". */
export function dayLabel(day: string): string {
  const ms = Date.parse(`${day}T00:00:00.000Z`);
  const date = new Date(ms);
  const weekday = WEEKDAY_NAMES[(date.getUTCDay() + 6) % 7];
  return `${weekday}, ${date.getUTCDate()} ${MONTH_NAMES[date.getUTCMonth()]} ${date.getUTCFullYear()}`;
}

interface CalendarCell {
  day: string;
  dayOfMonth: number;
  inMonth: boolean;
}

/**
 * 42 cells (six Monday-first weeks); neighbouring-month days are flagged `inMonth: false` so two
 * panes side by side can leave shared filler days blank.
 */
export function utcMonthGrid({ year, month }: Month): CalendarCell[] {
  const first = Date.UTC(year, month, 1);
  const firstMonth = new Date(first).getUTCMonth();
  const leading = (new Date(first).getUTCDay() + 6) % 7;
  const start = first - leading * DAY_MS;
  return Array.from({ length: 42 }, (_, i) => {
    const date = new Date(start + i * DAY_MS);
    return {
      day: utcDayKey(date.getTime()),
      dayOfMonth: date.getUTCDate(),
      inMonth: date.getUTCMonth() === firstMonth,
    };
  });
}

/** Inclusive day count of a range, for the day-count note in the picker. */
export function dayCount(from: string, to: string): number {
  return (
    Math.round((Date.parse(`${to}T00:00:00.000Z`) - Date.parse(`${from}T00:00:00.000Z`)) / DAY_MS) +
    1
  );
}

/**
 * An explicit range wins over `preset`; invalid parts are dropped rather than sent. The upper bound
 * is inclusive to the end of the named minute (`23:59:59.999` for a bare day).
 */
export function dateFilterBounds(filter: DateFilter, now: number = Date.now()): DateBounds {
  const range = normalizeRange(filter);
  if (range) {
    return {
      from: range.from ? `${range.from}T${range.fromTime ?? '00:00'}:00.000Z` : undefined,
      to: range.to ? `${range.to}T${range.toTime ?? '23:59'}:59.999Z` : undefined,
    };
  }
  if (filter.preset !== undefined && Number.isFinite(filter.preset)) {
    return { from: daysAgoCutoffIso(filter.preset, now) };
  }
  return {};
}

export interface RangeParts {
  from?: string;
  to?: string;
  fromTime?: string;
  toTime?: string;
}

/**
 * True for a present but unreadable part; absence is an open end. Callers use this to block
 * applying a range that `normalizeRange` would otherwise silently trim.
 */
export function hasMalformedParts(parts: RangeParts): boolean {
  return (
    (Boolean(parts.from) && !isValidDay(parts.from!)) ||
    (Boolean(parts.to) && !isValidDay(parts.to!)) ||
    (Boolean(parts.fromTime) && !isValidTime(parts.fromTime!)) ||
    (Boolean(parts.toTime) && !isValidTime(parts.toTime!))
  );
}

/** Keeps only the valid parts and orders the ends; null when neither end survives. */
function normalizeRange(parts: RangeParts): RangeParts | null {
  const from = parts.from && isValidDay(parts.from) ? parts.from : undefined;
  const to = parts.to && isValidDay(parts.to) ? parts.to : undefined;
  const fromTime = parts.fromTime && isValidTime(parts.fromTime) ? parts.fromTime : undefined;
  const toTime = parts.toTime && isValidTime(parts.toTime) ? parts.toTime : undefined;
  if (!from && !to) return null;
  // Reversed ends are swapped whole so each time of day stays with its own date.
  if (from && to && from > to) return { from: to, to: from, fromTime: toTime, toTime: fromTime };
  // Within a single day only the times are swapped, so the window is never inverted.
  if (from && to && from === to && fromTime && toTime && fromTime > toTime)
    return { from, to, fromTime: toTime, toTime: fromTime };
  return { from, to, fromTime, toTime };
}

function stamp(day: string, time?: string): string {
  return time ? `${day} ${time}` : day;
}

/** Pill/button text for an explicit range. */
function rangeLabel(parts: RangeParts): string {
  const { from, to, fromTime, toTime } = parts;
  if (from && to) {
    if (from === to && !fromTime && !toTime) return from;
    if (from === to) return `${from} ${fromTime ?? '00:00'}–${toTime ?? '23:59'}`;
    return `${stamp(from, fromTime)} → ${stamp(to, toTime)}`;
  }
  return from ? `since ${stamp(from, fromTime)}` : `until ${stamp(to!, toTime)}`;
}

export function presetDateFilter(days: number): DateFilter {
  const preset = DATE_PRESETS.find((p) => p.days === days);
  return { preset: days, label: preset?.label ?? `Last ${days} days` };
}

/** Filter for a picker draft; null when nothing valid was entered. */
export function rangeDateFilter(parts: RangeParts): DateFilter | null {
  const range = normalizeRange(parts);
  if (!range) return null;
  return { ...range, label: rangeLabel(range) };
}

/** `2026-07-18 06:00` from an ISO instant, without seconds. */
export function formatBound(instant: string): string {
  return `${instant.slice(0, 10)} ${instant.slice(11, 16)}`;
}
