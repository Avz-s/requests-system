import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { RequestDto, statusLabel } from '../../models/request';
import { filtersOf, hasFilters } from '../../models/request-query';
import { RequestsStore } from '../../state/requests-store';
import { BulkStatusDialog, BulkStatusDialogData } from '../bulk-status-dialog/bulk-status-dialog';
import { FilterBar } from '../filter-bar/filter-bar';
import { HistoryDrawer, HistoryDrawerData } from '../history-drawer/history-drawer';
import { RequestTable } from '../request-table/request-table';
import { StatusDialog, StatusDialogData, StatusDialogResult } from '../status-dialog/status-dialog';
import { SummaryPanel } from '../summary-panel/summary-panel';

/**
 * Container: owns the store for this page, passes its state to the display components and
 * opens the dialogs. After any change it reloads the list and the summary (the server's cache
 * entry was removed after the commit), so totals and rows are never left stale.
 */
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
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  protected readonly filtered = computed(() => hasFilters(filtersOf(this.store.query())));

  protected async changeStatus(request: RequestDto): Promise<void> {
    const ref = this.dialog.open<StatusDialog, StatusDialogData, StatusDialogResult>(StatusDialog, {
      data: { request },
      width: '440px',
      autoFocus: 'first-tabbable',
    });
    const result = await firstValueFrom(ref.afterClosed());
    if (result?.updated) {
      this.snackBar.open(`Request #${result.updated.id} is now ${statusLabel(result.updated.status)}.`, undefined, {
        duration: 4000,
      });
    }

    if (result?.changed) {
      this.store.reload();
    }
  }

  protected showHistory(request: RequestDto): void {
    this.dialog.open<HistoryDrawer, HistoryDrawerData>(HistoryDrawer, {
      data: { request },
      width: '420px',
      maxWidth: '100vw',
      height: '100dvh',
      position: { right: '0', top: '0' },
      panelClass: 'side-panel',
      autoFocus: 'dialog',
    });
  }

  protected async bulkChange(): Promise<void> {
    const requests = this.store.selectedRows();
    if (requests.length === 0) {
      return;
    }

    const ref = this.dialog.open<BulkStatusDialog, BulkStatusDialogData, boolean>(BulkStatusDialog, {
      data: { requests },
      width: '520px',
      autoFocus: 'first-tabbable',
    });
    if (await firstValueFrom(ref.afterClosed())) {
      this.store.clearSelection();
      this.store.reload();
    }
  }
}
