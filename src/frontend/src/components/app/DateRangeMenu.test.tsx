import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { DateRangeMenu } from './DateRangeMenu';
import { dateFilterBounds, type DateFilter } from './dateRange';

// Today, the future-day cutoff and the open months all derive from the clock, so it is pinned.
const NOW = new Date('2026-07-25T14:32:11.500Z');

beforeEach(() => {
  vi.useFakeTimers({ shouldAdvanceTime: true, now: NOW });
});
afterEach(() => {
  vi.useRealTimers();
  // jsdom has no matchMedia, so the picker falls back to the two-pane layout; the narrow-viewport
  // stub must not leak between tests.
  delete (window as { matchMedia?: unknown }).matchMedia;
});

/** Reports every media query as unmatched: the picker's below-`sm` single-pane layout. */
function narrowViewport() {
  window.matchMedia = ((query: string) => ({
    matches: false,
    media: query,
    onchange: null,
    addEventListener: () => {},
    removeEventListener: () => {},
    dispatchEvent: () => false,
  })) as unknown as typeof window.matchMedia;
}

function open(value: DateFilter | null = null) {
  const onChange = vi.fn();
  const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });
  render(<DateRangeMenu value={value} onChange={onChange} />);
  return { onChange, user, trigger: screen.getByRole('button', { expanded: false }) };
}

/** The day cell for a UTC day, in the month pane it belongs to. */
function day(label: string) {
  return screen.getAllByRole('button', { name: label }).find((b) => b.dataset.day) ?? null;
}

describe('DateRangeMenu', () => {
  it('applies a preset in one click', async () => {
    const { onChange, user, trigger } = open();
    await user.click(trigger);
    await user.click(screen.getByRole('button', { name: 'Last 7 days' }));

    expect(onChange).toHaveBeenCalledWith({ preset: 7, label: 'Last 7 days' });
  });

  it('picks a range with two clicks and applies the days it showed as selected', async () => {
    const { onChange, user, trigger } = open();
    await user.click(trigger);
    await user.click(day('Saturday, 18 July 2026')!);
    await user.click(day('Monday, 20 July 2026')!);
    await user.click(screen.getByRole('button', { name: 'Apply range' }));

    const filter = onChange.mock.calls[0][0] as DateFilter;
    expect(filter).toMatchObject({ from: '2026-07-18', to: '2026-07-20' });
    expect(dateFilterBounds(filter, NOW.getTime())).toEqual({
      from: '2026-07-18T00:00:00.000Z',
      to: '2026-07-20T23:59:59.999Z',
    });
  });

  it('reads a range typed into the fields, and shows the instants it resolves to', async () => {
    const { onChange, user, trigger } = open();
    await user.click(trigger);
    await user.type(screen.getByLabelText('From (UTC)'), '2026-07-18');
    await user.type(screen.getByLabelText('To (UTC)'), '2026-07-20');

    // The resolved UTC window is shown before applying.
    expect(screen.getByText(/2026-07-18 00:00 → 2026-07-20 23:59/)).toBeInTheDocument();
    expect(screen.getByText(/3 days/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Apply range' }));
    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({ from: '2026-07-18', to: '2026-07-20' }),
    );
  });

  it('refuses to apply a malformed date and says what the format is', async () => {
    const { onChange, user, trigger } = open();
    await user.click(trigger);
    await user.type(screen.getByLabelText('From (UTC)'), '18/07/2026');

    expect(screen.getByRole('alert')).toHaveTextContent('yyyy-mm-dd');
    expect(screen.getByRole('button', { name: 'Apply range' })).toBeDisabled();
    expect(onChange).not.toHaveBeenCalled();
  });

  // Enter in a field applies through the same malformed guard as the button.
  it('refuses to apply on Enter while a time is malformed, as the button does', async () => {
    const { onChange, user, trigger } = open();
    await user.click(trigger);
    await user.type(screen.getByLabelText('From (UTC)'), '2026-07-18');
    await user.type(screen.getByLabelText('From time of day (UTC)'), '9:00');

    expect(screen.getByRole('alert')).toHaveTextContent('HH:mm');
    expect(screen.getByRole('button', { name: 'Apply range' })).toBeDisabled();

    await user.keyboard('{Enter}');
    expect(onChange).not.toHaveBeenCalled();
    // Still open so the error can be read and corrected.
    expect(screen.getByRole('dialog')).toBeInTheDocument();
  });

  it('applies on Enter once the time is readable', async () => {
    const { onChange, user, trigger } = open();
    await user.click(trigger);
    await user.type(screen.getByLabelText('From (UTC)'), '2026-07-18');
    await user.type(screen.getByLabelText('From time of day (UTC)'), '09:00');
    await user.keyboard('{Enter}');

    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({ from: '2026-07-18', fromTime: '09:00' }),
    );
  });

  it('offers no day past today, which cannot hold a report', async () => {
    const { user, trigger } = open();
    await user.click(trigger);

    expect(day('Saturday, 25 July 2026')).toBeEnabled();
    expect(day('Sunday, 26 July 2026')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Next month' })).toBeDisabled();
  });

  it('clears the filter from the rail', async () => {
    const { onChange, user, trigger } = open({ preset: 7, label: 'Last 7 days' });
    await user.click(trigger);
    await user.click(screen.getByRole('button', { name: 'All time' }));

    expect(onChange).toHaveBeenCalledWith(null);
  });

  it('reopens on the applied range rather than on today', async () => {
    const { user, trigger } = open({ from: '2026-03-04', to: '2026-03-09', label: 'x' });
    await user.click(trigger);

    expect(screen.getByLabelText('From (UTC)')).toHaveValue('2026-03-04');
    expect(screen.getByRole('grid', { name: 'March 2026' })).toBeInTheDocument();
  });

  // Saved views may hold arbitrary text; it is not shown as a date.
  it('opens with empty fields when the stored range is not parseable', async () => {
    const { user, trigger } = open({ from: 'last tuesday', to: '', label: 'last tuesday' });
    await user.click(trigger);

    expect(screen.getByLabelText('From (UTC)')).toHaveValue('');
  });

  it('walks the grid with the arrow keys and selects with Enter', async () => {
    const { onChange, user, trigger } = open({ from: '2026-07-18', to: '2026-07-18', label: 'x' });
    await user.click(trigger);

    day('Saturday, 18 July 2026')!.focus();
    await user.keyboard('{ArrowRight}{ArrowDown}'); // 19th, then the 26th (past today, refused)
    expect(day('Sunday, 19 July 2026')).toHaveFocus();

    await user.keyboard('{Enter}');
    await user.click(screen.getByRole('button', { name: 'Apply range' }));
    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ from: '2026-07-19' }));
  });

  // The focused day starts in the left pane, which is not rendered below the breakpoint; the grid's
  // only tab stop must still be reachable.
  it('keeps the calendar keyboard-reachable when only one month pane fits', async () => {
    narrowViewport();
    const { user, trigger } = open({ from: '2026-03-04', to: '2026-03-09', label: 'x' });
    await user.click(trigger);

    // One pane, showing the month the range starts in.
    expect(screen.getAllByRole('grid')).toHaveLength(1);
    expect(screen.getByRole('grid', { name: 'March 2026' })).toBeInTheDocument();

    const stops = screen
      .getAllByRole('button')
      .filter((b) => b.dataset.day !== undefined && b.tabIndex === 0);
    expect(stops).toHaveLength(1);
    expect(stops[0]).toHaveAccessibleName('Wednesday, 4 March 2026');
  });

  // A stored range in the future passes the format check; the only tab stop must not land on a
  // disabled future day.
  it('keeps the tab stop off future days when the stored range is in the future', async () => {
    const { user, trigger } = open({ from: '2026-09-10', to: '2026-09-12', label: 'x' });
    await user.click(trigger);

    const stops = screen
      .getAllByRole('button')
      .filter((b) => b.dataset.day !== undefined && b.tabIndex === 0);
    expect(stops).toHaveLength(1);
    expect(stops[0]).toBeEnabled();

    // Next stops at the current month.
    expect(screen.getByRole('button', { name: 'Next month' })).toBeDisabled();
  });

  it('walks the single visible pane with the arrow keys', async () => {
    narrowViewport();
    const { user, trigger } = open({ from: '2026-03-04', to: '2026-03-04', label: 'x' });
    await user.click(trigger);

    day('Wednesday, 4 March 2026')!.focus();
    // Stepping back off the start of the visible month pages to the previous month, which becomes
    // the one rendered pane.
    await user.keyboard('{ArrowUp}');
    expect(day('Wednesday, 25 February 2026')).toHaveFocus();
    expect(screen.getAllByRole('grid')).toHaveLength(1);
    expect(screen.getByRole('grid', { name: 'February 2026' })).toBeInTheDocument();
  });

  // A no-op key must not leave a pending focus request; typing moves the focused day and the caret
  // must stay in the field.
  it('a no-op arrow key does not later pull focus out of the date fields', async () => {
    const { user, trigger } = open({ from: '2026-07-20', to: '2026-07-20', label: 'x' });
    await user.click(trigger);

    // Home on a Monday does not move the focused day.
    day('Monday, 20 July 2026')!.focus();
    await user.keyboard('{Home}');

    const field = screen.getByLabelText('From (UTC)');
    await user.clear(field);
    await user.type(field, '2026-07-18');
    expect(field).toHaveFocus();
  });

  it('returns focus to the trigger when dismissed with Escape', async () => {
    const { user, trigger } = open();
    await user.click(trigger);
    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();
  });
});
