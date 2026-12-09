import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ColumnDef } from '@tanstack/react-table';
import { StatusBadge, ProviderBadge, LinkTypeBadge } from './Badge';
import { SegmentedControl } from './SegmentedControl';
import { StatTile } from './StatTile';
import { DataGrid } from './DataGrid';
import { DonutChart } from './charts/DonutChart';
import { LineChart } from './charts/LineChart';
import { Pager } from './Pager';

interface Row {
  id: string;
  name: string;
}

describe('component kit smoke', () => {
  it('renders badges with their mapped labels', () => {
    render(
      <>
        <StatusBadge status="Fixed" />
        <ProviderBadge provider="NexusModsMod" />
        <LinkTypeBadge linkType="ByAPIConfirmation" />
      </>,
    );
    expect(screen.getByText('Fixed')).toBeInTheDocument();
    expect(screen.getByText('Nexus Mods')).toBeInTheDocument();
    expect(screen.getByText('API-confirmed')).toBeInTheDocument();
  });

  it('renders a segmented control with the active option', () => {
    render(
      <SegmentedControl
        segments={[
          { value: 'a', label: 'Alpha' },
          { value: 'b', label: 'Beta' },
        ]}
        value="a"
        onChange={() => {}}
      />,
    );
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    expect(screen.getByText('Beta')).toBeInTheDocument();
  });

  it('renders a data grid with rows and an empty state', () => {
    const columns: ColumnDef<Row, unknown>[] = [
      { accessorKey: 'id', header: 'Id' },
      { accessorKey: 'name', header: 'Name' },
    ];
    render(<DataGrid columns={columns} data={[{ id: 'M-1', name: 'Harmony' }]} />);
    expect(screen.getByText('Harmony')).toBeInTheDocument();

    render(<DataGrid columns={columns} data={[]} empty="Nothing here" />);
    expect(screen.getByText('Nothing here')).toBeInTheDocument();
  });

  it('renders React Aria selection checkboxes and fires row actions', async () => {
    const user = userEvent.setup();
    const onRowClick = vi.fn();
    const onSelectionChange = vi.fn();
    const columns: ColumnDef<Row, unknown>[] = [{ accessorKey: 'name', header: 'Name' }];
    render(
      <DataGrid
        aria-label="Test grid"
        columns={columns}
        data={[{ id: 'M-1', name: 'Harmony' }]}
        rowId={(r) => r.id}
        onRowClick={onRowClick}
        selectionMode="multiple"
        selectedKeys={new Set()}
        onSelectionChange={onSelectionChange}
      />,
    );

    // React Aria renders the selection checkboxes: one "select all" in the header plus one per row.
    expect(screen.getByRole('checkbox', { name: 'Select all' })).toBeInTheDocument();
    expect(screen.getAllByRole('checkbox')).toHaveLength(2);

    // Clicking the row body fires the row action, not selection.
    await user.click(screen.getByText('Harmony'));
    expect(onRowClick).toHaveBeenCalledWith({ id: 'M-1', name: 'Harmony' });
  });

  it('renders charts and a stat tile without throwing', () => {
    render(
      <>
        <StatTile label="New this week" value={128} tone="gold" />
        <DonutChart
          total="31.2k"
          segments={[
            { label: 'NRE', value: 44, color: '#b0a069' },
            { label: 'Other', value: 10, color: '#b9b5a8' },
          ]}
        />
        <LineChart
          series={[{ label: 'downloads', color: '#b0a069', points: [1, 5, 3, 8] }]}
          xLabels={['a', 'b', 'c', 'd']}
        />
      </>,
    );
    expect(screen.getByText('New this week')).toBeInTheDocument();
    expect(screen.getByText('31.2k')).toBeInTheDocument();
  });

  it('renders a pager with windowed pages', () => {
    render(
      <Pager
        page={5}
        pageCount={20}
        pageSize={50}
        rangeLabel="1–50 of 1,000"
        onPage={() => {}}
        onPageSize={() => {}}
      />,
    );
    expect(screen.getByText('1–50 of 1,000')).toBeInTheDocument();
    expect(screen.getByText('20')).toBeInTheDocument();
  });
});
