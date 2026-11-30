import type { ReactNode } from 'react';
import { cx } from '../../lib/cx';
import { EmptyState } from './Loading';
import styles from './ui.module.css';

export interface Column<T> {
  key: string;
  header: ReactNode;
  render?: (row: T) => ReactNode;
  align?: 'left' | 'right' | 'center';
  className?: string;
}

export interface DataTableProps<T> {
  columns: Array<Column<T>>;
  rows: readonly T[];
  rowKey: (row: T, index: number) => string;
  caption?: ReactNode;
  emptyState?: ReactNode;
  className?: string;
}

function defaultCell<T>(row: T, key: string): ReactNode {
  const value = (row as Record<string, unknown>)[key];

  if (value === null || value === undefined) {
    return '—';
  }

  if (typeof value === 'string' || typeof value === 'number') {
    return value;
  }

  return '—';
}

export function DataTable<T>({
  columns,
  rows,
  rowKey,
  caption,
  emptyState,
  className,
}: DataTableProps<T>) {
  if (rows.length === 0) {
    return (
      <>
        {emptyState ?? (
          <EmptyState
            icon="layers"
            title="Nothing to show yet"
            description="This view has no records. Once the relevant phase is implemented, data will appear here."
          />
        )}
      </>
    );
  }

  return (
    <div className={cx(styles.tableWrap, className)}>
      <table className={styles.table}>
        {caption ? <caption className={styles.tableCaption}>{caption}</caption> : null}
        <thead>
          <tr>
            {columns.map((column) => (
              <th
                key={column.key}
                scope="col"
                className={cx(
                  column.align === 'right' && styles.alignRight,
                  column.align === 'center' && styles.alignCenter,
                  column.className,
                )}
              >
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row, index) => (
            <tr key={rowKey(row, index)}>
              {columns.map((column) => (
                <td
                  key={column.key}
                  className={cx(
                    column.align === 'right' && styles.alignRight,
                    column.align === 'center' && styles.alignCenter,
                    column.className,
                  )}
                >
                  {column.render ? column.render(row) : defaultCell(row, column.key)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
