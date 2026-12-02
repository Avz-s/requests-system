import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { filtersOf, hasFilters } from '../../models/request-query';
import { RequestsStore } from '../../state/requests-store';
import { FilterBar } from '../filter-bar/filter-bar';
import { RequestTable } from '../request-table/request-table';
import { SummaryPanel } from '../summary-panel/summary-panel';

/** Container: owns the store for this page and passes its state to the display components. */
@Component({
  selector: 'app-requests-page',
  imports: [FilterBar, RequestTable, SummaryPanel],
  providers: [RequestsStore],
  templateUrl: './requests-page.html',
  styleUrl: './requests-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RequestsPage {
  protected readonly store = inject(RequestsStore);
  protected readonly filtered = computed(() => hasFilters(filtersOf(this.store.query())));
}
