import { describe, it, expect, vi } from 'vitest';
import { useState } from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ColumnDef } from '@tanstack/react-table';
import { DataGrid } from './DataGrid';

interface Row {
  id: string;
  name: string;
}

const DATA: Row[] = [
  { id: 'a', name: 'Alpha' },
  { id: 'b', name: 'Beta' },
  { id: 'c', name: 'Gamma' },
];
const COLUMNS: ColumnDef<Row, unknown>[] = [{ accessorKey: 'name', header: 'Name' }];

function Harness({ onOpen }: { onOpen: (r: Row) => void }) {
  const [sel, setSel] = useState<Set<string>>(new Set());
  return (
    <>
      <DataGrid
        aria-label="Reports"
        columns={COLUMNS}
        data={DATA}
        rowId={(r) => r.id}
        selectionMode="multiple"
        selectedKeys={sel}
        onSelectionChange={setSel}
        onRowClick={onOpen}
      />
      <div data-testid="sel">{[...sel].sort().join(',')}</div>
    </>
  );
}

// Rows are action-primary: a click always opens; selection lives in an independent checkbox column.
describe('DataGrid action-primary rows + independent checkbox selection', () => {
  it('a row checkbox selects only that row and does not open it', async () => {
    const user = userEvent.setup();
    const onOpen = vi.fn();
    render(<Harness onOpen={onOpen} />);

    await user.click(screen.getByRole('checkbox', { name: 'Select a' }));
    expect(screen.getByTestId('sel')).toHaveTextContent('a');
    expect(onOpen).not.toHaveBeenCalled();
  });

  it('the header checkbox selects all rows', async () => {
    const user = userEvent.setup();
    render(<Harness onOpen={vi.fn()} />);

    await user.click(screen.getByRole('checkbox', { name: 'Select all' }));
    expect(screen.getByTestId('sel')).toHaveTextContent('a,b,c');
  });

  it('Space toggles the focused row; Enter opens it', async () => {
    const user = userEvent.setup();
    const onOpen = vi.fn();
    render(<Harness onOpen={onOpen} />);

    const firstRow = screen.getAllByRole('row')[1]; // row 0 is the header
    firstRow.focus();

    await user.keyboard(' ');
    expect(screen.getByTestId('sel')).toHaveTextContent('a');
    expect(onOpen).not.toHaveBeenCalled();

    await user.keyboard(' ');
    expect(screen.getByTestId('sel').textContent).toBe('');

    await user.keyboard('{Enter}');
    expect(onOpen).toHaveBeenCalledWith({ id: 'a', name: 'Alpha' });
  });

  it('clicking a row body opens it while another row is selected', async () => {
    const user = userEvent.setup();
    const onOpen = vi.fn();
    render(<Harness onOpen={onOpen} />);

    await user.click(screen.getByRole('checkbox', { name: 'Select a' }));
    expect(screen.getByTestId('sel')).toHaveTextContent('a');

    // Clicking a row body opens it rather than toggling its checkbox.
    await user.click(screen.getByText('Beta'));
    expect(onOpen).toHaveBeenCalledWith({ id: 'b', name: 'Beta' });
    expect(screen.getByTestId('sel')).toHaveTextContent('a');
  });
});
