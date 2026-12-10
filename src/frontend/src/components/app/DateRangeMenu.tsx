import { Calendar, ChevronDown, ChevronLeft, ChevronRight } from 'lucide-react';
import { useCallback, useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import { useDismiss } from './useDismiss';
import { Button } from './Button';
import { cn } from '@/lib/cn';
import { useMediaQuery } from '@/lib/useMediaQuery';
import {
  DATE_PRESETS,
  WEEKDAY_INITIALS,
  WEEKDAY_NAMES,
  addUtcDays,
  addUtcMonths,
  dateFilterBounds,
  dayCount,
  dayLabel,
  firstOfMonth,
  formatBound,
  hasMalformedParts,
  isValidDay,
  isValidTime,
  lastDayOfMonth,
  monthLabel,
  monthOf,
  monthsFrom,
  presetDateFilter,
  rangeDateFilter,
  sameMonth,
  todayKey,
  utcMonthGrid,
  type DateFilter,
  type Month,
  type RangeParts,
} from './dateRange';

interface Draft {
  from: string;
  to: string;
  fromTime: string;
  toTime: string;
}

const EMPTY_DRAFT: Draft = { from: '', to: '', fromTime: '', toTime: '' };

function draftOf(value: DateFilter | null): Draft {
  if (!value) return EMPTY_DRAFT;
  return {
    from: value.from && isValidDay(value.from) ? value.from : '',
    to: value.to && isValidDay(value.to) ? value.to : '',
    fromTime: value.fromTime && isValidTime(value.fromTime) ? value.fromTime : '',
    toTime: value.toTime && isValidTime(value.toTime) ? value.toTime : '',
  };
}

function partsOf(draft: Draft): RangeParts {
  return {
    from: draft.from || undefined,
    to: draft.to || undefined,
    fromTime: draft.fromTime || undefined,
    toTime: draft.toTime || undefined,
  };
}

/** Breakpoint at which the second month pane appears; matches the `sm:` utilities below. */
const TWO_PANE_QUERY = '(min-width: 640px)';

/**
 * Anchored to a rendered pane (a month behind in single-pane view) and capped at the current month,
 * so a stored range in the future does not open the picker on two months of disabled days.
 */
function initialView(draft: Draft, today: string, wide: boolean): Month {
  const thisMonth = monthOf(today);
  const requested = monthOf(draft.from || today);
  const anchor = monthsFrom(requested, thisMonth) > 0 ? thisMonth : requested;
  return wide && !sameMonth(anchor, thisMonth) ? anchor : addUtcMonths(anchor, -1);
}

/**
 * UTC date filter: relative presets, or a range typed or picked as `yyyy-mm-dd` with an optional
 * `HH:mm`; either end alone is open-ended.
 */
export function DateRangeMenu({
  value,
  onChange,
}: {
  value: DateFilter | null;
  onChange: (f: DateFilter | null) => void;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const gridRef = useRef<HTMLDivElement>(null);
  const fieldId = useId();
  // Read in JS as well as CSS: the second pane is omitted from the DOM so the roving tabindex never
  // lands inside it.
  const wide = useMediaQuery(TWO_PANE_QUERY, true);
  const [open, setOpen] = useState(false);
  const [draft, setDraft] = useState<Draft>(() => draftOf(value));
  // First click of a two-click range plus the day under the cursor; together they preview the range
  // before it is committed to the draft.
  const [anchor, setAnchor] = useState<string | null>(null);
  const [hovered, setHovered] = useState<string | null>(null);
  // Read once per open so the today ring and future-day cutoff stay fixed mid-interaction.
  const [today, setToday] = useState(todayKey);
  const [view, setView] = useState<Month>(() => initialView(draftOf(value), todayKey(), wide));
  const [focusedDay, setFocusedDay] = useState(() => draftOf(value).from || todayKey());

  const close = useCallback(() => {
    // Focus returns to the trigger only when it was inside the popover; an outside click keeps
    // whatever it landed on.
    const hadFocus = ref.current?.contains(document.activeElement) ?? false;
    setOpen(false);
    setAnchor(null);
    setHovered(null);
    if (hadFocus) triggerRef.current?.focus();
  }, []);
  useDismiss(ref, open, close);

  const openMenu = () => {
    const next = draftOf(value);
    const now = todayKey();
    setDraft(next);
    setToday(now);
    setView(initialView(next, now, wide));
    setFocusedDay(next.from || now);
    setAnchor(null);
    setHovered(null);
    setOpen(true);
  };

  const rightPane = addUtcMonths(view, 1);
  /** Months on screen for a given left-pane month; only the right one in single-pane view. */
  const panesOf = (v: Month): Month[] => (wide ? [v, addUtcMonths(v, 1)] : [addUtcMonths(v, 1)]);
  const panes = panesOf(view);
  const shows = (day: string) => panes.some((m) => sameMonth(m, monthOf(day)));
  // `>=` because a stored future range can put `rightPane` past the current month.
  const atLatestMonth = monthsFrom(rightPane, monthOf(today)) >= 0;
  /**
   * Left-pane month that brings `month` on screen. `preferLeft` picks the pane when two show;
   * in single-pane view the only rendered pane is the right one.
   */
  const viewRevealing = (month: Month, preferLeft: boolean): Month =>
    wide && preferLeft ? month : addUtcMonths(month, -1);
  // The grid's only tab stop must sit in a rendered pane on an enabled day; clamped on every render
  // so it holds through a resize.
  const focusable = (day: string) => shows(day) && day <= today;
  const focused = focusable(focusedDay)
    ? focusedDay
    : // Today when on screen, else the pane's first day.
      panes.some((m) => sameMonth(m, monthOf(today)))
      ? today
      : firstOfMonth(rightPane);
  // Set when a key moves the focused day: paging the single-pane layout can unmount the focused
  // button before the layout effect below runs.
  const carryFocusRef = useRef(false);
  const focusDay = (day: string) => {
    carryFocusRef.current = true;
    setFocusedDay(day);
  };

  // Roving tabindex: the focused day is the grid's only tab stop, so arrow keys must move real DOM
  // focus too. Layout effect so focus lands before the new month paints.
  useLayoutEffect(() => {
    // Consumed even when closed so a request cannot outlive its interaction.
    const carry = carryFocusRef.current;
    carryFocusRef.current = false;
    if (!open) return;
    const grid = gridRef.current;
    if (!grid) return;
    // Focus is either still in the grid, or a key moved the focused day and its button unmounted.
    if (!carry && !grid.contains(document.activeElement)) return;
    grid.querySelector<HTMLButtonElement>(`[data-day="${focused}"]`)?.focus();
  }, [focused, open]);

  const applyRange = (parts: RangeParts) => {
    // Enter in either field lands here too, so the malformed guard cannot live on the Apply button
    // alone.
    if (hasMalformedParts(parts)) return;
    const filter = rangeDateFilter(parts);
    if (!filter) return;
    onChange(filter);
    close();
  };

  const clear = () => {
    setDraft(EMPTY_DRAFT);
    onChange(null);
    close();
  };

  const pickDay = (day: string) => {
    if (anchor === null) {
      setAnchor(day);
      setDraft((d) => ({ ...d, from: day, to: day }));
    } else {
      const [from, to] = anchor <= day ? [anchor, day] : [day, anchor];
      setAnchor(null);
      setDraft((d) => ({ ...d, from, to }));
    }
    setFocusedDay(day);
  };

  // Typing a date walks the calendar to it so the fields and the grid agree.
  const setTypedDay = (end: 'from' | 'to', text: string) => {
    // The calendar moves but focus stays in the field being typed in.
    carryFocusRef.current = false;
    setDraft((d) => (end === 'from' ? { ...d, from: text } : { ...d, to: text }));
    setAnchor(null);
    if (!isValidDay(text)) return;
    setFocusedDay(text);
    if (!shows(text)) setView(viewRevealing(monthOf(text), end === 'from'));
  };

  const setTypedTime = (end: 'from' | 'to', text: string) => {
    setDraft((d) => (end === 'from' ? { ...d, fromTime: text } : { ...d, toTime: text }));
  };

  /** Moves the focused day, paging the calendar when it steps out of the visible months. */
  const moveFocus = (delta: number) => {
    const next = addUtcDays(focused, delta);
    // Home on a Monday or End on a Sunday is a no-op; leave no focus request pending.
    if (next === focused) return;
    if (next > today) return; // the grid stops at today
    focusDay(next);
    if (!shows(next)) setView(viewRevealing(monthOf(next), delta < 0));
  };

  /** Pages the calendar, keeping the tab stop on screen by pulling the focused day along. */
  const pageView = (delta: number) => {
    const next = addUtcMonths(view, delta);
    setView(next);
    // Tested against the panes after paging, not the ones on screen now.
    const after = panesOf(next);
    if (!after.some((m) => sameMonth(m, monthOf(focused)))) {
      setFocusedDay(firstOfMonth(delta < 0 ? after[0] : after[after.length - 1]));
    }
  };

  const onGridKeyDown = (e: KeyboardEvent) => {
    const steps: Record<string, number> = {
      ArrowLeft: -1,
      ArrowRight: 1,
      ArrowUp: -7,
      ArrowDown: 7,
    };
    if (e.key in steps) {
      e.preventDefault();
      moveFocus(steps[e.key]);
      return;
    }
    if (e.key === 'Home' || e.key === 'End') {
      e.preventDefault();
      // Monday to Sunday of the focused week, matching the column order.
      const weekday = (new Date(`${focused}T00:00:00.000Z`).getUTCDay() + 6) % 7;
      moveFocus(e.key === 'Home' ? -weekday : 6 - weekday);
      return;
    }
    if (e.key === 'PageUp' || e.key === 'PageDown') {
      e.preventDefault();
      const month = addUtcMonths(monthOf(focused), e.key === 'PageUp' ? -1 : 1);
      // Clamp the day so 31 January plus one month lands on the 28th.
      const next =
        firstOfMonth(month).slice(0, 8) +
        String(Math.min(Number(focused.slice(8, 10)), lastDayOfMonth(month))).padStart(2, '0');
      if (next > today) return;
      focusDay(next);
      if (!shows(next)) setView(viewRevealing(month, e.key === 'PageUp'));
    }
  };

  // The range being drawn, else the committed draft; both ends inclusive.
  const selection =
    anchor !== null && hovered !== null
      ? { from: anchor <= hovered ? anchor : hovered, to: anchor <= hovered ? hovered : anchor }
      : { from: draft.from, to: draft.to };
  // While a range is being drawn the fields and summary follow the preview.
  const shown: Draft = { ...draft, from: selection.from, to: selection.to };

  // The draft read as a filter; drives the resolved-window summary and gates Apply.
  const preview = rangeDateFilter(partsOf(shown));
  const bounds = preview ? dateFilterBounds(preview) : null;
  const days = preview?.from && preview.to ? dayCount(preview.from, preview.to) : 0;
  // Same test `applyRange` refuses on, so the error, the disabled button and Enter agree.
  const malformed = hasMalformedParts(partsOf(shown));
  // Non-null only when the active filter is a preset rather than an explicit range.
  const activePreset =
    value && value.preset !== undefined && !value.from && !value.to ? value.preset : null;

  const renderMonth = (month: Month, className: string) => {
    const cells = utcMonthGrid(month);
    // Only weeks the month reaches into; the neighbouring months' filler days belong to the other
    // pane, so no day appears twice.
    const weeks = Array.from({ length: 6 }, (_, week) =>
      cells.slice(week * 7, week * 7 + 7),
    ).filter((week) => week.some((cell) => cell.inMonth));
    return (
      <div
        role="grid"
        aria-label={monthLabel(month)}
        onKeyDown={onGridKeyDown}
        className={cn('select-none', className)}
      >
        <div role="row" className="mb-1 grid grid-cols-7">
          {WEEKDAY_INITIALS.map((initial, i) => (
            <div
              key={initial}
              role="columnheader"
              aria-label={WEEKDAY_NAMES[i]}
              className="py-1 text-center text-[11px] font-medium text-tx4"
            >
              <span aria-hidden="true">{initial}</span>
            </div>
          ))}
        </div>
        {weeks.map((week) => (
          <div key={week[0].day} role="row" className="grid grid-cols-7">
            {week.map((cell) => {
              if (!cell.inMonth) return <div key={cell.day} role="gridcell" className="h-8" />;
              const future = cell.day > today;
              const isFrom = cell.day === selection.from;
              const isTo = cell.day === selection.to;
              const endpoint = isFrom || isTo;
              const inRange =
                Boolean(selection.from) &&
                Boolean(selection.to) &&
                cell.day > selection.from &&
                cell.day < selection.to;
              return (
                <div key={cell.day} role="gridcell" aria-selected={endpoint || inRange}>
                  <button
                    type="button"
                    data-day={cell.day}
                    tabIndex={cell.day === focused ? 0 : -1}
                    disabled={future}
                    aria-label={dayLabel(cell.day)}
                    aria-current={cell.day === today ? 'date' : undefined}
                    onClick={() => pickDay(cell.day)}
                    onMouseEnter={() => setHovered(cell.day)}
                    onFocus={() => anchor !== null && setHovered(cell.day)}
                    className={cn(
                      'h-8 w-full text-center text-[13px] tabular-nums transition-colors',
                      // Endpoints round outward so a multi-day range reads as one continuous bar.
                      isFrom && isTo && 'rounded-[6px]',
                      isFrom && !isTo && 'rounded-l-[6px]',
                      isTo && !isFrom && 'rounded-r-[6px]',
                      endpoint && 'bg-gold font-medium text-gold-on',
                      // Neutral ink inside the range: --gold-tx has no dark-theme value and reads
                      // as olive on olive over --goldsel.
                      inRange && 'bg-goldbg text-tx1',
                      !endpoint && !inRange && 'text-tx2 hover:bg-hl',
                      future && 'cursor-not-allowed text-tx5 opacity-40 hover:bg-transparent',
                      cell.day === today && !endpoint && 'ring-1 ring-inset ring-gold',
                      'focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-gold',
                    )}
                  >
                    {cell.dayOfMonth}
                  </button>
                </div>
              );
            })}
          </div>
        ))}
      </div>
    );
  };

  const dateField = (
    end: 'from' | 'to',
    label: string,
    dayValue: string,
    timeValue: string,
    timePlaceholder: string,
  ) => (
    <div className="flex min-w-0 flex-1 flex-col gap-1">
      <label className="text-[11px] font-medium text-tx4" htmlFor={`${fieldId}-${end}`}>
        {label} <span className="font-normal opacity-80">(UTC)</span>
      </label>
      <div className="flex gap-1">
        <input
          id={`${fieldId}-${end}`}
          value={dayValue}
          inputMode="numeric"
          placeholder="yyyy-mm-dd"
          aria-invalid={Boolean(dayValue) && !isValidDay(dayValue)}
          aria-describedby={malformed ? `${fieldId}-error` : undefined}
          onChange={(e) => setTypedDay(end, e.target.value.trim())}
          onKeyDown={(e) => e.key === 'Enter' && applyRange(partsOf(shown))}
          className="min-w-0 flex-1 rounded-input border border-bd3 bg-sf px-2 py-1.5 font-mono text-[13px] text-tx1 outline-none placeholder:text-tx4 focus:border-gold aria-invalid:border-danger"
        />
        <input
          value={timeValue}
          inputMode="numeric"
          placeholder={timePlaceholder}
          aria-label={`${label} time of day (UTC)`}
          aria-invalid={Boolean(timeValue) && !isValidTime(timeValue)}
          aria-describedby={malformed ? `${fieldId}-error` : undefined}
          onChange={(e) => setTypedTime(end, e.target.value.trim())}
          onKeyDown={(e) => e.key === 'Enter' && applyRange(partsOf(shown))}
          className="w-[58px] shrink-0 rounded-input border border-bd3 bg-sf px-2 py-1.5 font-mono text-[13px] text-tx1 outline-none placeholder:text-tx4 focus:border-gold aria-invalid:border-danger"
        />
      </div>
    </div>
  );

  return (
    <div ref={ref} className="relative inline-block">
      <Button
        ref={triggerRef}
        aria-haspopup="dialog"
        aria-expanded={open}
        onClick={() => (open ? close() : openMenu())}
        className={cn('max-w-[300px]', value && 'border-goldbd2 text-gold-tx')}
      >
        <Calendar className="text-tx4" />
        <span className={cn('truncate', value && activePreset === null && 'font-mono text-[12px]')}>
          {value ? value.label : 'Date'}
        </span>
        <ChevronDown size={14} className="text-tx4" />
      </Button>
      {open && (
        <div
          role="dialog"
          aria-label="Filter by date (UTC)"
          style={{ boxShadow: 'var(--sh-pop)' }}
          className="absolute right-0 z-30 mt-1 w-[min(92vw,545px)] rounded-card border border-bd1 bg-sf"
        >
          <div className="flex flex-col sm:flex-row">
            {/* Presets apply on click without going through Apply. */}
            <div className="flex shrink-0 flex-wrap gap-1 border-b border-bd2 p-2 sm:w-[132px] sm:flex-col sm:border-b-0 sm:border-r">
              {DATE_PRESETS.map((p) => (
                <button
                  key={p.days}
                  type="button"
                  aria-pressed={activePreset === p.days}
                  onClick={() => {
                    onChange(presetDateFilter(p.days));
                    close();
                  }}
                  className={cn(
                    'rounded-[6px] px-2 py-1.5 text-left text-[13px] transition-colors hover:bg-hl sm:w-full',
                    activePreset === p.days ? 'bg-goldsel font-medium text-gold-tx' : 'text-tx2',
                  )}
                >
                  {p.label}
                </button>
              ))}
              <div aria-hidden="true" className="hidden border-t border-bd2 sm:my-1 sm:block" />
              <button
                type="button"
                onClick={clear}
                className="rounded-[6px] px-2 py-1.5 text-left text-[13px] text-tx3 transition-colors hover:bg-hl sm:w-full"
              >
                All time
              </button>
            </div>

            <div className="min-w-0 flex-1 p-2">
              <div className="mb-1 flex items-center gap-1">
                <button
                  type="button"
                  aria-label="Previous month"
                  onClick={() => pageView(-1)}
                  className="flex h-7 w-7 items-center justify-center rounded-[6px] text-tx3 transition-colors hover:bg-hl"
                >
                  <ChevronLeft />
                </button>
                {/* Each label centres over its own pane. */}
                <div
                  aria-live="polite"
                  className="flex flex-1 gap-3 text-[13px] font-medium text-tx2"
                >
                  {wide && <span className="flex-1 text-center">{monthLabel(view)}</span>}
                  <span className="flex-1 text-center">{monthLabel(rightPane)}</span>
                </div>
                <button
                  type="button"
                  aria-label="Next month"
                  disabled={atLatestMonth}
                  onClick={() => pageView(1)}
                  className="flex h-7 w-7 items-center justify-center rounded-[6px] text-tx3 transition-colors hover:bg-hl disabled:opacity-30 disabled:hover:bg-transparent"
                >
                  <ChevronRight />
                </button>
              </div>
              <div ref={gridRef} onMouseLeave={() => setHovered(null)} className="flex gap-3">
                {/* A narrow popover shows only the later month. The other is left out of the DOM
                    rather than hidden, so the roving tabindex cannot land inside it. */}
                {wide && renderMonth(view, 'min-w-0 flex-1')}
                {renderMonth(rightPane, 'min-w-0 flex-1')}
              </div>
            </div>
          </div>

          <div className="border-t border-bd2 p-2">
            <div className="flex items-end gap-2">
              {dateField('from', 'From', shown.from, shown.fromTime, '00:00')}
              <span className="pb-2 text-tx4" aria-hidden="true">
                →
              </span>
              {dateField('to', 'To', shown.to, shown.toTime, '23:59')}
            </div>

            {/* Echoes the bounds the query will use. */}
            <div className="mt-2 min-h-[18px] text-[12px] leading-[18px]">
              {malformed ? (
                <span id={`${fieldId}-error`} role="alert" className="text-danger">
                  Dates are yyyy-mm-dd, times are HH:mm — both UTC.
                </span>
              ) : bounds ? (
                <span className="text-tx3">
                  <span className="font-mono text-tx2">
                    {bounds.from ? formatBound(bounds.from) : 'anything'}
                    {' → '}
                    {bounds.to ? formatBound(bounds.to) : 'now'}
                  </span>{' '}
                  UTC
                  {days > 0 && (
                    <span className="text-tx4"> · {days === 1 ? '1 day' : `${days} days`}</span>
                  )}
                </span>
              ) : (
                <span className="text-tx4">
                  Click a day to start the range, then a second to end it. One end alone is
                  open-ended.
                </span>
              )}
            </div>

            <div className="mt-2 flex items-center justify-end gap-2">
              <Button variant="ghost" onClick={close}>
                Cancel
              </Button>
              <Button
                variant="primary"
                disabled={!preview || malformed}
                onClick={() => applyRange(partsOf(shown))}
              >
                Apply range
              </Button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
