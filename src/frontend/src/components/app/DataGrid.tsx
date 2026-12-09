import { ArrowDown, ArrowUp, ArrowUpDown } from 'lucide-react';
import {
  flexRender,
  getCoreRowModel,
  useReactTable,
  type ColumnDef,
  type RowData,
} from '@tanstack/react-table';
import { useEffect, useRef, type CSSProperties, type Key } from 'react';
import {
  Table,
  TableHeader,
  TableBody,
  Column,
  Row,
  Cell,
  type SortDescriptor,
} from 'react-aria-components';
import { cn } from '@/lib/cn';
import { Skeleton } from './Skeleton';
import { apiErrorMessage } from '@/api/http';

// A column with a `sortKey` renders a sortable header wired to server-side sorting; the key is
// the backend model property name (WithSort / the Sieve `sorts` param).
declare module '@tanstack/react-table' {
  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  interface ColumnMeta<TData extends RowData, TValue> {
    sortKey?: string;
  }
}

export interface SortState {
  key: string;
  desc: boolean;
}

// True when a key event targets an interactive control (checkbox, link, button), so the row-level
// Space shortcut does not also fire for it.
function targetIsInteractive(target: EventTarget | null): boolean {
  return (
    target instanceof Element &&
    !!target.closest(
      'input, button, a, select, textarea, label, [role="button"], [role="menuitem"]',
    )
  );
}

interface DataGridProps<T> {
  columns: ColumnDef<T, unknown>[];
  data: T[];
  /** Row activation; fires on click or Enter and never competes with selection. */
  onRowClick?: (row: T) => void;
  rowClassName?: (row: T) => string | undefined;
  rowStyle?: (row: T) => CSSProperties | undefined;
  empty?: React.ReactNode;
  /** First-load state: renders shimmer rows in place of the empty message. */
  loading?: boolean;
  /** A failed load; shown instead of `empty` so a failure never reads as "no rows". */
  error?: unknown;
  onRetry?: () => void;
  sort?: SortState | null;
  onSortChange?: (key: string) => void;
  /** Stable per-row key used for row actions and the checkbox column. */
  rowId?: (row: T) => string;
  /** Multi-select via an independent checkbox column (checkbox or Space); row click still opens. */
  selectionMode?: 'none' | 'multiple';
  selectedKeys?: Set<string>;
  onSelectionChange?: (keys: Set<string>) => void;
  /** Accessible table name; React Aria requires one. */
  'aria-label'?: string;
}

// Native checkbox: React Aria's Checkbox inside a Table is bound to the row-selection slot, and
// this column stays independent of React Aria selection.
function GridCheckbox({
  checked,
  indeterminate,
  onChange,
  'aria-label': ariaLabel,
}: {
  checked: boolean;
  indeterminate?: boolean;
  onChange: (value: boolean) => void;
  'aria-label'?: string;
}) {
  const ref = useRef<HTMLInputElement>(null);
  useEffect(() => {
    if (ref.current) ref.current.indeterminate = !!indeterminate && !checked;
  }, [indeterminate, checked]);
  return (
    <input
      ref={ref}
      type="checkbox"
      aria-label={ariaLabel}
      checked={checked}
      onChange={(e) => onChange(e.target.checked)}
      // Keep the press from bubbling to React Aria's row action.
      onPointerDown={(e) => e.stopPropagation()}
      onMouseDown={(e) => e.stopPropagation()}
      onClick={(e) => e.stopPropagation()}
      className="h-3.5 w-3.5 cursor-pointer align-middle accent-gold"
    />
  );
}

// Placeholder rows for the first load; plain divs since there is no data model yet.
function SkeletonRows({
  columns,
  rows = 8,
  'aria-label': ariaLabel,
}: {
  columns: number;
  rows?: number;
  'aria-label'?: string;
}) {
  const widths = ['62%', '80%', '45%', '70%', '55%'];
  return (
    <div
      className="px-4 py-2"
      role="status"
      aria-label={`Loading ${ariaLabel ?? 'data'}`}
      aria-busy
    >
      {Array.from({ length: rows }, (_, r) => (
        <div key={r} className="flex items-center gap-4 border-b border-bd2 py-3 last:border-0">
          {Array.from({ length: Math.max(columns, 1) }, (_, c) => (
            <Skeleton
              key={c}
              className="h-3.5 flex-1"
              // Alternating widths so the shimmer reads as tabular content.
              style={{ maxWidth: widths[(r + c) % widths.length] }}
            />
          ))}
        </div>
      ))}
    </div>
  );
}

// Headless TanStack Table (columns and sort model) rendered through React Aria's Table. Rows are
// action-primary (click or Enter opens); an optional checkbox column adds independent multi-select.
export function DataGrid<T>({
  columns,
  data,
  onRowClick,
  rowClassName,
  rowStyle,
  empty,
  loading = false,
  error,
  onRetry,
  sort,
  onSortChange,
  rowId,
  selectionMode = 'none',
  selectedKeys,
  onSelectionChange,
  'aria-label': ariaLabel = 'Data grid',
}: DataGridProps<T>) {
  // eslint-disable-next-line react-hooks/incompatible-library -- TanStack Table v8; the React Compiler is not used
  const table = useReactTable({
    data,
    columns,
    getCoreRowModel: getCoreRowModel(),
  });

  if (data.length === 0 && loading) {
    return (
      <SkeletonRows
        columns={columns.length + (selectionMode === 'multiple' ? 1 : 0)}
        aria-label={ariaLabel}
      />
    );
  }

  if (data.length === 0 && error) {
    return (
      <div role="alert" className="px-4 py-10 text-center text-[13px] text-danger">
        {apiErrorMessage(error, 'Could not load this list.')}
        {onRetry && (
          <>
            {' '}
            <button type="button" onClick={onRetry} className="text-gold-tx">
              Retry
            </button>
          </>
        )}
      </div>
    );
  }

  if (data.length === 0 && empty) {
    return <div className="px-4 py-10 text-center text-[13px] text-tx3">{empty}</div>;
  }

  const rows = table.getRowModel().rows;
  const keyOf = (row: (typeof rows)[number]) => rowId?.(row.original) ?? row.id;
  const byKey = new Map(rows.map((row) => [keyOf(row), row.original]));

  const hasSelection = selectionMode === 'multiple' && !!onSelectionChange;
  const selected = selectedKeys ?? new Set<string>();
  const allKeys = rows.map(keyOf);
  const allSelected = hasSelection && allKeys.length > 0 && allKeys.every((k) => selected.has(k));
  const someSelected = hasSelection && !allSelected && allKeys.some((k) => selected.has(k));

  const toggleAll = (value: boolean) => onSelectionChange?.(new Set(value ? allKeys : []));
  const toggleOne = (key: string, value: boolean) => {
    const next = new Set(selected);
    if (value) next.add(key);
    else next.delete(key);
    onSelectionChange?.(next);
  };

  const sortDescriptor: SortDescriptor | undefined = sort
    ? { column: sort.key, direction: sort.desc ? 'descending' : 'ascending' }
    : undefined;

  const headerGroup = table.getHeaderGroups()[0];
  // React Aria labels each row by its first row-header column.
  const firstDataColIndex = headerGroup.headers.findIndex((h) => !h.isPlaceholder);

  // Capture phase: React Aria's Row has no onKeyDown and consumes Space for type-ahead.
  const onGridKeyDownCapture = (e: React.KeyboardEvent<HTMLDivElement>) => {
    if (e.key !== ' ' || !hasSelection || targetIsInteractive(e.target)) return;
    const rowKey = (e.target as Element).closest('[data-key]')?.getAttribute('data-key');
    if (!rowKey) return;
    e.preventDefault();
    e.stopPropagation();
    toggleOne(rowKey, !selected.has(rowKey));
  };

  return (
    <div
      className="overflow-x-auto"
      onKeyDownCapture={hasSelection ? onGridKeyDownCapture : undefined}
    >
      <Table
        aria-label={ariaLabel}
        className="w-full border-collapse text-[13px]"
        onRowAction={
          onRowClick
            ? (key: Key) => {
                const original = byKey.get(String(key));
                if (original !== undefined) onRowClick(original);
              }
            : undefined
        }
        sortDescriptor={sortDescriptor}
        onSortChange={
          onSortChange ? (d: SortDescriptor) => onSortChange(String(d.column)) : undefined
        }
      >
        <TableHeader className="border-b border-bd2 bg-sf2">
          {hasSelection && (
            <Column className="w-9 px-2 py-2.5 first:pl-4">
              <GridCheckbox
                aria-label="Select all"
                checked={allSelected}
                indeterminate={someSelected}
                onChange={toggleAll}
              />
            </Column>
          )}
          {headerGroup.headers.map((header, i) => {
            const sortKey = header.column.columnDef.meta?.sortKey;
            const sortable = !!sortKey && !!onSortChange;
            const active = sortable && sort?.key === sortKey;
            const size = header.getSize();
            const content = header.isPlaceholder
              ? null
              : flexRender(header.column.columnDef.header, header.getContext());
            return (
              <Column
                // Key must match the React Aria `id`; a mounted Column whose id changes throws.
                key={sortKey ?? header.column.id}
                id={sortKey ?? header.column.id}
                isRowHeader={i === firstDataColIndex}
                allowsSorting={sortable}
                className={cn(
                  'px-2 py-2.5 text-left text-[12px] font-medium text-tx3 outline-none first:pl-4 last:pr-4',
                  sortable && 'cursor-pointer data-focus-visible:text-tx1 hover:text-tx1',
                  active && 'text-tx1',
                )}
                style={{ width: size === 150 ? undefined : size }}
              >
                <span className="inline-flex items-center gap-1">
                  {content}
                  {sortable && (
                    <span className={cn(active ? 'text-gold-tx' : 'text-tx5')}>
                      {active ? (
                        sort!.desc ? (
                          <ArrowDown size={12} />
                        ) : (
                          <ArrowUp size={12} />
                        )
                      ) : (
                        <ArrowUpDown size={12} />
                      )}
                    </span>
                  )}
                </span>
              </Column>
            );
          })}
        </TableHeader>
        <TableBody>
          {rows.map((row) => {
            const key = keyOf(row);
            const isSelected = hasSelection && selected.has(key);
            return (
              <Row
                key={key}
                id={key}
                className={({ isFocusVisible }) =>
                  cn(
                    // `group` lets a cell reveal a secondary affordance on row hover.
                    'group border-b border-bd2 outline-none last:border-0',
                    onRowClick && 'cursor-pointer hover:bg-hl',
                    isSelected && 'bg-hl',
                    isFocusVisible && 'ring-2 ring-inset ring-gold',
                    rowClassName?.(row.original),
                  )
                }
                style={rowStyle?.(row.original)}
              >
                {hasSelection && (
                  <Cell className="px-2 py-2.5 align-middle first:pl-4">
                    <GridCheckbox
                      aria-label={`Select ${key}`}
                      checked={selected.has(key)}
                      onChange={(v) => toggleOne(key, v)}
                    />
                  </Cell>
                )}
                {row.getVisibleCells().map((cell) => (
                  <Cell key={cell.id} className="px-2 py-2.5 align-middle first:pl-4 last:pr-4">
                    {flexRender(cell.column.columnDef.cell, cell.getContext())}
                  </Cell>
                ))}
              </Row>
            );
          })}
        </TableBody>
      </Table>
    </div>
  );
}
