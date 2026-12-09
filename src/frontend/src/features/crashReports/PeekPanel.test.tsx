import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ApiError } from '@/api/http';
import type { CrashReportRow } from './types';
import { PeekPanel } from './PeekPanel';

const update = {
  save: vi.fn(),
  reset: vi.fn(),
  savingId: null as string | null,
  isPending: false,
  isPaused: false,
  isSuccess: false,
  error: null as unknown,
};
vi.mock('./api', () => ({ useCrashReportUpdate: () => update }));

const ROW: CrashReportRow = {
  id: 'r1',
  file: 'AAAA',
  url: '',
  version: '14',
  runtime: null,
  fp: 'FP1',
  mv: '',
  exception: 'System.NullReferenceException',
  message: 'boom',
  module: 'Bannerlord.Harmony',
  game: 'v1.2.12',
  date: '2026-07-01 00:00',
  status: 'New',
  fpStatus: 'Unresolved',
  comment: '',
  days: 1,
  involved: [],
  versions: {},
};

function renderPanel(row: CrashReportRow = ROW, extra: { onClose?: () => void } = {}) {
  const props = {
    fpCount: 1,
    onClose: extra.onClose ?? (() => {}),
    onPrev: () => {},
    onNext: () => {},
    onFilterFp: () => {},
    onFilterModule: () => {},
  };
  const view = render(<PeekPanel row={row} {...props} />);
  return {
    ...view,
    rerenderRow: (r: CrashReportRow) => view.rerender(<PeekPanel row={r} {...props} />),
  };
}

describe('PeekPanel save', () => {
  beforeEach(() => {
    Object.assign(update, {
      savingId: null,
      isPending: false,
      isPaused: false,
      isSuccess: false,
      error: null,
    });
    update.save.mockClear();
  });

  it('names its fields and pluralises the fingerprint count', () => {
    renderPanel();
    expect(screen.getByLabelText('Status')).toBeInTheDocument();
    expect(screen.getByLabelText('Comment')).toBeInTheDocument();
    expect(screen.getByText('1 report shares this fingerprint')).toBeInTheDocument();
  });

  it('says Saved only once the server accepted, and not after a further edit', async () => {
    const user = userEvent.setup();
    const { rerenderRow } = renderPanel();
    await user.type(screen.getByLabelText('Comment'), 'mine');
    await user.click(screen.getByRole('button', { name: 'Save' }));
    expect(update.save).toHaveBeenCalledWith('r1', 'New', 'mine');

    Object.assign(update, { savingId: 'r1', isPending: true });
    rerenderRow({ ...ROW });
    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled();

    Object.assign(update, { isPending: false, isSuccess: true });
    rerenderRow({ ...ROW });
    expect(screen.getByRole('button', { name: 'Saved' })).toBeInTheDocument();

    await user.type(screen.getByLabelText('Comment'), '!');
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument();
  });

  it('shows a failure instead of Saved', async () => {
    const user = userEvent.setup();
    const { rerenderRow } = renderPanel();
    await user.click(screen.getByRole('button', { name: 'Save' }));
    Object.assign(update, {
      savingId: 'r1',
      error: new ApiError(500, { error: { detail: 'Database is down.' } }),
    });
    rerenderRow({ ...ROW });
    expect(screen.getByRole('alert')).toHaveTextContent('Database is down.');
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument();
  });

  it('says an offline save is queued, not saved', async () => {
    const user = userEvent.setup();
    const { rerenderRow } = renderPanel();
    await user.click(screen.getByRole('button', { name: 'Save' }));
    Object.assign(update, { savingId: 'r1', isPaused: true });
    rerenderRow({ ...ROW });
    expect(screen.getByRole('button', { name: 'Queued' })).toBeDisabled();
    expect(screen.getByRole('alert')).toHaveTextContent(/offline/);
  });
});

describe('PeekPanel form reset', () => {
  it('keeps unsaved edits when a refetch hands over a new object for the same report', async () => {
    const user = userEvent.setup();
    const { rerenderRow } = renderPanel();
    await user.type(screen.getByLabelText('Comment'), 'draft');
    rerenderRow({ ...ROW });
    expect(screen.getByLabelText('Comment')).toHaveValue('draft');
  });

  it('takes changed server values when the form is not dirty', () => {
    const { rerenderRow } = renderPanel();
    rerenderRow({ ...ROW, status: 'Fixed', comment: 'done' });
    expect(screen.getByLabelText('Status')).toHaveValue('Fixed');
    expect(screen.getByLabelText('Comment')).toHaveValue('done');
  });

  it('resets for another report', async () => {
    const user = userEvent.setup();
    const { rerenderRow } = renderPanel();
    await user.type(screen.getByLabelText('Comment'), 'draft');
    rerenderRow({ ...ROW, id: 'r2', comment: 'other' });
    expect(screen.getByLabelText('Comment')).toHaveValue('other');
  });
});

describe('PeekPanel Escape', () => {
  it('closes the panel, but leaves a focused field first', () => {
    const onClose = vi.fn();
    renderPanel(ROW, { onClose });
    const comment = screen.getByLabelText('Comment');
    comment.focus();
    fireEvent.keyDown(comment, { key: 'Escape' });
    expect(onClose).not.toHaveBeenCalled();
    expect(comment).not.toHaveFocus();
    fireEvent.keyDown(document.body, { key: 'Escape' });
    expect(onClose).toHaveBeenCalledOnce();
  });
});
