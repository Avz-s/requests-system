import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatRadioModule } from '@angular/material/radio';
import { firstValueFrom } from 'rxjs';
import { describeError } from '../../../../core/problem-details';
import { UserNameService } from '../../../../core/user-name/user-name.service';
import { RequestsApiService } from '../../api/requests-api.service';
import { REQUEST_STATUSES, RequestDto, RequestStatus, statusLabel } from '../../models/request';
import { BulkStatusResult, StatusChangeOutcome, allowedTargets } from '../../models/status-change';

export interface BulkStatusDialogData {
  requests: RequestDto[];
}

/** One line of the result: the request as sent, and what happened to it. */
interface ResultRow {
  id: number;
  title: string;
  outcome: StatusChangeOutcome;
  text: string;
}

/**
 * Changes the selected requests (current page only, Q27) to one status. Offers every status
 * at least one of them can move to, and warns how many cannot; those are sent anyway and the
 * API reports them as not allowed (Q28). Partial success (Q03): the result lists every item.
 * Closes with true when anything was sent, so the page reloads.
 */
@Component({
  selector: 'app-bulk-status-dialog',
  imports: [MatButtonModule, MatDialogModule, MatProgressBarModule, MatRadioModule],
  templateUrl: './bulk-status-dialog.html',
  styleUrl: './bulk-status-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BulkStatusDialog {
  private readonly api = inject(RequestsApiService);
  private readonly userName = inject(UserNameService);
  private readonly ref = inject<MatDialogRef<BulkStatusDialog, boolean>>(MatDialogRef);

  protected readonly statusLabel = statusLabel;
  protected readonly requests = inject<BulkStatusDialogData>(MAT_DIALOG_DATA).requests;

  protected readonly targets = REQUEST_STATUSES.filter((status) =>
    this.requests.some((request) => allowedTargets(request.status).includes(status)),
  );
  protected readonly target = signal<RequestStatus | null>(this.targets.length === 1 ? this.targets[0] : null);
  protected readonly cannotMove = computed(() => {
    const target = this.target();
    return target ? this.requests.filter((request) => !allowedTargets(request.status).includes(target)).length : 0;
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly result = signal<BulkStatusResult | null>(null);
  protected readonly rows = computed(() => (this.result()?.items ?? []).map((outcome) => this.toRow(outcome)));

  protected async send(): Promise<void> {
    const target = this.target();
    if (!target || this.busy() || !(await this.userName.require())) {
      return;
    }

    this.busy.set(true);
    this.ref.disableClose = true;
    this.error.set(null);
    try {
      const items = this.requests.map((request) => ({ id: request.id, expectedVersion: request.version }));
      this.result.set(await firstValueFrom(this.api.bulkStatus(target, items)));
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
      this.ref.disableClose = false;
    }
  }

  protected close(): void {
    this.ref.close(this.result() !== null);
  }

  private toRow(outcome: StatusChangeOutcome): ResultRow {
    const sent = this.requests.find((request) => request.id === outcome.requestId);
    const now = outcome.request ? statusLabel(outcome.request.status) : '';
    const text = {
      Updated: `Updated to ${now}`,
      Conflict: outcome.request ? `Not changed: someone else changed it first (now ${now})` : 'Not changed: it no longer exists',
      InvalidTransition: `Not allowed from ${now}`,
      NotFound: 'Not changed: it no longer exists',
    }[outcome.kind];
    return { id: outcome.requestId, title: sent?.title ?? '', outcome, text };
  }
}
