import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatPaginatorIntl, MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { PagedResult, RequestDto, statusLabel } from '../../models/request';
import { PAGE_SIZES, RequestQuery, SORT_FIELDS, SortDir, SortField, filtersOf, hasFilters } from '../../models/request-query';
import { Loadable } from '../../state/requests-store';
import { RangeLabelIntl } from './range-label';

const SORT_TEXT: Record<SortField, Record<SortDir, string>> = {
  createdAt: { desc: 'newest created first', asc: 'oldest created first' },
  updatedAt: { desc: 'most recently updated first', asc: 'least recently updated first' },
  priority: { desc: 'highest priority first', asc: 'lowest priority first' },
  status: { asc: 'by status, New first', desc: 'by status, Completed first' },
  title: { asc: 'by title, A to Z', desc: 'by title, Z to A' },
};

/** One page of requests with server-side sorting and paging. Display only; emits what the user asks for. */
@Component({
  selector: 'app-request-table',
  imports: [
    DatePipe, DecimalPipe, MatButtonModule, MatCheckboxModule, MatPaginatorModule, MatProgressBarModule, MatSortModule, MatTableModule,
  ],
  providers: [{ provide: MatPaginatorIntl, useClass: RangeLabelIntl }],
  templateUrl: './request-table.html',
  styleUrl: './request-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RequestTable {
  readonly state = input.required<Loadable<PagedResult<RequestDto>>>();
  readonly query = input.required<RequestQuery>();
  readonly filtered = input(false);

  readonly sortChange = output<{ sortBy: SortField; sortDir: SortDir }>();
  readonly pageChange = output<{ page: number; pageSize: number }>();
  readonly retry = output();
  readonly clearFilters = output();
  readonly clearSearch = output();

  /** Rows selected for a bulk change (current page only, Q27). */
  readonly selectedIds = input<ReadonlySet<number>>(new Set());
  readonly toggleRow = output<number>();
  readonly toggleAll = output();
  readonly clearSelection = output();
  readonly bulkChange = output();
  readonly changeStatus = output<RequestDto>();
  readonly showHistory = output<RequestDto>();

  protected readonly columns = [
    'select', 'id', 'title', 'organizationName', 'status', 'priority', 'assignedTo', 'createdAt', 'updatedAt', 'actions',
  ];
  protected readonly pageSizes = PAGE_SIZES;
  protected readonly statusLabel = statusLabel;
  protected readonly data = computed(() => this.state().data);
  protected readonly rows = computed(() => this.data()?.items ?? []);
  protected readonly total = computed(() => this.data()?.totalCount ?? 0);
  protected readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.query().pageSize)));
  protected readonly selectedCount = computed(() => this.rows().filter((row) => this.selectedIds().has(row.id)).length);
  protected readonly allSelected = computed(() => this.rows().length > 0 && this.selectedCount() === this.rows().length);
  protected readonly sortText = computed(() => SORT_TEXT[this.query().sortBy][this.query().sortDir]);
  protected readonly isEmpty = computed(() => !this.state().loading && !this.state().error && this.total() === 0 && !!this.data());
  protected readonly pastEnd = computed(() => {
    const data = this.data();
    return !this.state().loading && !!data && data.totalCount > 0 && data.items.length === 0;
  });

  /** The search term, when other filters are on too, so the empty state can offer to drop only the search. */
  protected readonly searchWithOtherFilters = computed(() => {
    const filters = filtersOf(this.query());
    return !!filters.search && hasFilters({ ...filters, search: undefined });
  });

  protected onSort(sort: Sort): void {
    const field = SORT_FIELDS.find((f) => f === sort.active);
    if (field) {
      this.sortChange.emit({ sortBy: field, sortDir: sort.direction === 'asc' ? 'asc' : 'desc' });
    }
  }

  protected onPage(event: PageEvent): void {
    this.pageChange.emit({ page: event.pageIndex + 1, pageSize: event.pageSize });
  }

  /** The "Page n of N" box: applies on Enter or leaving the field, kept within 1..N. */
  protected jumpTo(input: HTMLInputElement): void {
    const wanted = Math.trunc(Number(input.value));
    const page = Number.isFinite(wanted) ? Math.min(Math.max(wanted, 1), this.totalPages()) : this.query().page;
    input.value = String(page);
    if (page !== this.query().page) {
      this.pageChange.emit({ page, pageSize: this.query().pageSize });
    }
  }
}
