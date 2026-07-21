import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnChanges, OnDestroy, Output, SimpleChanges } from '@angular/core';

export type SortDirection = 'asc' | 'desc' | '';
export interface DataTableColumn<T extends object> { key: keyof T & string; label: string; sortable?: boolean; cell?: (row: T) => string | number | null | undefined; }

@Component({ selector: 'app-data-table', standalone: true, imports: [CommonModule], templateUrl: './data-table.component.html', styleUrls: ['./data-table.component.css'] })
export class DataTableComponent<T extends object> implements OnChanges, OnDestroy {
  @Input() columns: DataTableColumn<T>[] = [];
  @Input() rows: T[] = [];
  @Input() caption = 'Data table';
  @Input() pageSizeOptions = [10, 25, 50];
  @Input() loading = false;
  @Input() error = '';
  @Input() searchPlaceholder = 'Search records';
  @Output() rowAction = new EventEmitter<T>();
  @Output() retry = new EventEmitter<void>();
  search = ''; page = 1; pageSize = 10; sortKey: keyof T & string | null = null; sortDirection: SortDirection = '';
  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  ngOnChanges(changes: SimpleChanges): void { if (changes['pageSizeOptions'] && this.pageSizeOptions.length) this.pageSize = this.pageSizeOptions[0]; this.clampPage(); }
  ngOnDestroy(): void { if (this.searchTimer) clearTimeout(this.searchTimer); }
  get filteredRows(): T[] {
    const needle = this.search.trim().toLocaleLowerCase();
    const filtered = needle ? this.rows.filter(row => this.columns.some(column => String(this.value(row, column)).toLocaleLowerCase().includes(needle))) : this.rows;
    if (!this.sortKey || !this.sortDirection) return filtered;
    const key = this.sortKey; const direction = this.sortDirection === 'asc' ? 1 : -1;
    return [...filtered].sort((a, b) => String(a[key] ?? '').localeCompare(String(b[key] ?? ''), undefined, { numeric: true }) * direction);
  }
  get pagedRows(): T[] { const start = (this.page - 1) * this.pageSize; return this.filteredRows.slice(start, start + this.pageSize); }
  get totalPages(): number { return Math.max(1, Math.ceil(this.filteredRows.length / this.pageSize)); }
  get rangeStart(): number { return this.filteredRows.length ? (this.page - 1) * this.pageSize + 1 : 0; }
  get rangeEnd(): number { return Math.min(this.page * this.pageSize, this.filteredRows.length); }
  value(row: T, column: DataTableColumn<T>): string | number { return column.cell?.(row) ?? (row[column.key] as string | number | null | undefined) ?? '—'; }
  onSearch(value: string): void { if (this.searchTimer) clearTimeout(this.searchTimer); this.searchTimer = setTimeout(() => { this.search = value; this.page = 1; }, 220); }
  sort(column: DataTableColumn<T>): void { if (!column.sortable) return; this.sortDirection = this.sortKey === column.key ? (this.sortDirection === 'asc' ? 'desc' : this.sortDirection === 'desc' ? '' : 'asc') : 'asc'; this.sortKey = this.sortDirection ? column.key : null; this.page = 1; }
  ariaSort(column: DataTableColumn<T>): 'ascending' | 'descending' | 'none' { return this.sortKey !== column.key || !this.sortDirection ? 'none' : this.sortDirection === 'asc' ? 'ascending' : 'descending'; }
  setPageSize(value: string): void { this.pageSize = Number(value); this.page = 1; }
  previous(): void { this.page = Math.max(1, this.page - 1); }
  next(): void { this.page = Math.min(this.totalPages, this.page + 1); }
  private clampPage(): void { this.page = Math.min(this.page, this.totalPages); }
}
