import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { REQUEST_STATUSES, RequestPriority, RequestStatus, statusLabel } from '../../models/request';
import { RequestFilters } from '../../models/request-query';
import { RequestSummary } from '../../models/summary';
import { Loadable } from '../../state/requests-store';

/** "Open" means not Completed (Q15). */
const OPEN_STATUSES: RequestStatus[] = ['New', 'InProgress', 'Waiting'];
const DETAILS_KEY = 'requests.summary.details';

/**
 * The summaries (Q15) for the current filters, as one compact strip with details on demand.
 * Each count can be selected to filter the table by it. Display only: the page applies the filter.
 * The strip keeps its size while the first answer loads, so the page below does not jump.
 */
@Component({
  selector: 'app-summary-panel',
  imports: [DecimalPipe, MatButtonModule, MatProgressBarModule],
  templateUrl: './summary-panel.html',
  styleUrl: './summary-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SummaryPanel {
  readonly state = input.required<Loadable<RequestSummary>>();
  readonly filtered = input(false);
  readonly retry = output();
  readonly applyFilter = output<Partial<RequestFilters>>();

  protected readonly statusLabel = statusLabel;
  protected readonly summary = computed(() => this.state().data);
  protected readonly showDetails = signal(readDetailsPreference());

  protected readonly statuses = computed(() =>
    REQUEST_STATUSES.map((status) => ({
      status,
      count: this.summary()?.byStatus.find((item) => item.status === status)?.count ?? 0,
    })),
  );

  protected readonly openTotal = computed(() =>
    (this.summary()?.openByPriority ?? []).reduce((sum, item) => sum + item.count, 0),
  );

  protected toggleDetails(): void {
    const next = !this.showDetails();
    this.showDetails.set(next);
    try {
      localStorage.setItem(DETAILS_KEY, String(next));
    } catch {
      // Storage can be blocked; the toggle still works for this visit.
    }
  }

  protected showOpen(): void {
    this.applyFilter.emit({ status: OPEN_STATUSES });
  }

  protected showStatus(status: RequestStatus): void {
    this.applyFilter.emit({ status: [status] });
  }

  protected showOpenPriority(priority: RequestPriority): void {
    this.applyFilter.emit({ status: OPEN_STATUSES, priority: [priority] });
  }

  protected showOpenFor(assignedTo: string): void {
    this.applyFilter.emit({ status: OPEN_STATUSES, assignedTo, unassigned: false });
  }
}

function readDetailsPreference(): boolean {
  try {
    return localStorage.getItem(DETAILS_KEY) === 'true';
  } catch {
    return false;
  }
}
