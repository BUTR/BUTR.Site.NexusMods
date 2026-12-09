import { describe, it, expect } from 'vitest';
import {
  dateFilterBounds,
  dayCount,
  daysAgoCutoffIso,
  isValidDay,
  isValidTime,
  presetDateFilter,
  rangeDateFilter,
  utcMonthGrid,
  type DateFilter,
} from './dateRange';

// A fixed mid-afternoon UTC "now": wall-clock or local-midnight leaks produce a different instant.
const NOW = Date.parse('2026-07-25T14:32:11.500Z');

describe('dateFilterBounds', () => {
  it('resolves a preset to the start of the UTC day that many days back, open-ended above', () => {
    expect(dateFilterBounds(presetDateFilter(7), NOW)).toEqual({
      from: '2026-07-18T00:00:00.000Z',
      to: undefined,
    });
  });

  it('quantizes a preset to the day, so the value is stable within a day', () => {
    const early = Date.parse('2026-07-25T00:00:00.000Z');
    expect(daysAgoCutoffIso(0, NOW)).toBe(daysAgoCutoffIso(0, early));
  });

  it('resolves an explicit range to both ends, the upper one inclusive of its last day', () => {
    const filter = rangeDateFilter({ from: '2026-07-18', to: '2026-07-20' })!;
    expect(dateFilterBounds(filter, NOW)).toEqual({
      from: '2026-07-18T00:00:00.000Z',
      to: '2026-07-20T23:59:59.999Z',
    });
  });

  it('honours a time of day on either end', () => {
    const filter = rangeDateFilter({
      from: '2026-07-18',
      to: '2026-07-18',
      fromTime: '06:30',
      toTime: '07:00',
    })!;
    expect(dateFilterBounds(filter, NOW)).toEqual({
      from: '2026-07-18T06:30:00.000Z',
      to: '2026-07-18T07:00:59.999Z',
    });
  });

  it('leaves the other end open when only one is given', () => {
    expect(dateFilterBounds(rangeDateFilter({ from: '2026-07-18' })!, NOW)).toEqual({
      from: '2026-07-18T00:00:00.000Z',
      to: undefined,
    });
    expect(dateFilterBounds(rangeDateFilter({ to: '2026-07-18' })!, NOW)).toEqual({
      from: undefined,
      to: '2026-07-18T23:59:59.999Z',
    });
  });

  it('puts a reversed range back in order, carrying each time with its own date', () => {
    const filter = rangeDateFilter({
      from: '2026-07-20',
      to: '2026-07-18',
      fromTime: '18:00',
      toTime: '09:00',
    })!;
    expect(dateFilterBounds(filter, NOW)).toEqual({
      from: '2026-07-18T09:00:00.000Z',
      to: '2026-07-20T18:00:59.999Z',
    });
  });

  // Within a single day the dates compare equal, so only the times are swapped.
  it('orders inverted times within a single day instead of applying an empty window', () => {
    const filter = rangeDateFilter({
      from: '2026-07-18',
      to: '2026-07-18',
      fromTime: '18:00',
      toTime: '06:00',
    })!;
    const bounds = dateFilterBounds(filter, NOW);
    expect(bounds).toEqual({
      from: '2026-07-18T06:00:00.000Z',
      to: '2026-07-18T18:00:59.999Z',
    });
    expect(Date.parse(bounds.from!)).toBeLessThan(Date.parse(bounds.to!));
  });

  it('prefers an explicit range over a preset left over from an older saved view', () => {
    const legacy: DateFilter = { preset: 30, from: '2026-07-18', to: '2026-07-19', label: 'x' };
    expect(dateFilterBounds(legacy, NOW).from).toBe('2026-07-18T00:00:00.000Z');
  });

  // Saved-view payloads may hold arbitrary text; it is dropped, not filtered on.
  it('ignores text that is not a date', () => {
    expect(dateFilterBounds({ from: 'yesterday', to: '', label: 'x' }, NOW)).toEqual({});
    expect(dateFilterBounds({ from: '2026-02-30', label: 'x' }, NOW)).toEqual({});
  });

  it('has no bounds at all when the filter carries neither a preset nor a range', () => {
    expect(dateFilterBounds({ label: 'x' }, NOW)).toEqual({});
  });
});

describe('rangeDateFilter', () => {
  it('labels a range, a single day and each open end', () => {
    expect(rangeDateFilter({ from: '2026-07-18', to: '2026-07-20' })?.label).toBe(
      '2026-07-18 → 2026-07-20',
    );
    expect(rangeDateFilter({ from: '2026-07-18', to: '2026-07-18' })?.label).toBe('2026-07-18');
    expect(rangeDateFilter({ from: '2026-07-18' })?.label).toBe('since 2026-07-18');
    expect(rangeDateFilter({ to: '2026-07-18' })?.label).toBe('until 2026-07-18');
  });

  it('shows the times in the label once either end has one', () => {
    expect(
      rangeDateFilter({ from: '2026-07-18', to: '2026-07-18', fromTime: '06:00' })?.label,
    ).toBe('2026-07-18 06:00–23:59');
  });

  it('is null when nothing usable was entered', () => {
    expect(rangeDateFilter({})).toBeNull();
    expect(rangeDateFilter({ from: '18/07/2026' })).toBeNull();
    // A time without a day has nothing to attach to.
    expect(rangeDateFilter({ fromTime: '06:00' })).toBeNull();
  });
});

describe('day and time validation', () => {
  it('rejects days that match the shape but are not dates', () => {
    expect(isValidDay('2026-07-18')).toBe(true);
    expect(isValidDay('2026-02-29')).toBe(false); // 2026 is not a leap year
    expect(isValidDay('2026-13-01')).toBe(false);
    expect(isValidDay('2026-7-18')).toBe(false);
  });

  it('accepts 24-hour times only', () => {
    expect(isValidTime('00:00')).toBe(true);
    expect(isValidTime('23:59')).toBe(true);
    expect(isValidTime('24:00')).toBe(false);
    expect(isValidTime('6:00')).toBe(false);
  });
});

describe('utcMonthGrid', () => {
  it('always fills six Monday-first weeks, flagging the days outside the month', () => {
    const july = utcMonthGrid({ year: 2026, month: 6 });
    expect(july).toHaveLength(42);
    // 1 July 2026 is a Wednesday, so the grid opens on Monday 29 June.
    expect(july[0]).toEqual({ day: '2026-06-29', dayOfMonth: 29, inMonth: false });
    expect(july[2]).toEqual({ day: '2026-07-01', dayOfMonth: 1, inMonth: true });
    expect(july.filter((c) => c.inMonth)).toHaveLength(31);
  });

  it('crosses a year boundary without gaps', () => {
    const december = utcMonthGrid({ year: 2026, month: 11 });
    expect(december.some((c) => c.day === '2027-01-01' && !c.inMonth)).toBe(true);
  });

  // Exact endpoints and uniform steps pin the grid to UTC days; a local-date grid would shift cells
  // by one in a fractional-offset timezone.
  it('is anchored on UTC days', () => {
    const july = utcMonthGrid({ year: 2026, month: 6 });
    const utc = (day: string) => Date.parse(`${day}T00:00:00.000Z`);

    expect(july[0].day).toBe('2026-06-29');
    expect(july[41].day).toBe('2026-08-09');
    expect(new Date(utc('2026-06-29')).getUTCDay()).toBe(1); // Monday-first, in UTC
    const steps = new Set(july.slice(1).map((c, i) => utc(c.day) - utc(july[i].day)));
    expect([...steps]).toEqual([86_400_000]);
  });
});

describe('dayCount', () => {
  it('counts both ends, and a DST-shifting month as its real length', () => {
    expect(dayCount('2026-07-18', '2026-07-18')).toBe(1);
    expect(dayCount('2026-07-18', '2026-07-25')).toBe(8);
    expect(dayCount('2026-03-01', '2026-03-31')).toBe(31);
  });
});
