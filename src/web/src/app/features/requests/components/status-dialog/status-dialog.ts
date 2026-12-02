import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatRadioModule } from '@angular/material/radio';
import { firstValueFrom } from 'rxjs';
import { describeError } from '../../../../core/problem-details';
import { UserNameService } from '../../../../core/user-name/user-name.service';
import { RequestsApiService } from '../../api/requests-api.service';
import { RequestDto, RequestStatus, statusLabel } from '../../models/request';
import { allowedTargets } from '../../models/status-change';

export interface StatusDialogData {
  request: RequestDto;
}

/** `updated`: the saved request. `changed`: the row on screen is out of date (saved, or changed by someone else). */
export interface StatusDialogResult {
  updated: RequestDto | null;
  changed: boolean;
}

/**
 * Changes one request's status. Offers only the allowed moves (Q02). When someone else changed
 * the request first (409) or the move is no longer allowed (422), it says so, reloads the request
 * and lets the user choose again: it never retries on its own.
 */
@Component({
  selector: 'app-status-dialog',
  imports: [MatButtonModule, MatDialogModule, MatProgressBarModule, MatRadioModule],
  templateUrl: './status-dialog.html',
  styleUrl: './status-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusDialog {
  private readonly api = inject(RequestsApiService);
  private readonly userName = inject(UserNameService);
  private readonly ref = inject<MatDialogRef<StatusDialog, StatusDialogResult>>(MatDialogRef);

  protected readonly statusLabel = statusLabel;
  protected readonly request = signal(inject<StatusDialogData>(MAT_DIALOG_DATA).request);
  protected readonly targets = computed(() => allowedTargets(this.request().status));
  protected readonly target = signal<RequestStatus | null>(onlyOne(this.targets()));
  protected readonly busy = signal(false);
  protected readonly gone = signal(false);
  /** A conflict or refusal: shown as a notice, the user decides what to do next. */
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  private changed = false;

  protected async save(): Promise<void> {
    const target = this.target();
    if (!target || this.busy() || !(await this.userName.require())) {
      return;
    }

    this.busy.set(true);
    this.ref.disableClose = true;
    this.notice.set(null);
    this.error.set(null);
    try {
      const updated = await firstValueFrom(this.api.changeStatus(this.request().id, target, this.request().version));
      this.ref.close({ updated, changed: true });
    } catch (error) {
      await this.handleFailure(error);
    } finally {
      this.busy.set(false);
      this.ref.disableClose = false;
    }
  }

  protected close(): void {
    this.ref.close({ updated: null, changed: this.changed });
  }

  private async handleFailure(error: unknown): Promise<void> {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === 404) {
      this.changed = true;
      this.gone.set(true);
      this.notice.set('This request no longer exists.');
      return;
    }

    if (status !== 409 && status !== 422) {
      this.error.set(describeError(error));
      return;
    }

    this.changed = true;
    await this.reload();
    const now = statusLabel(this.request().status);
    this.notice.set(
      status === 409
        ? `Someone else changed this request while you had it open. It is now ${now}. Nothing was saved; choose again.`
        : `That change is not allowed from ${now}. Nothing was saved.`,
    );
  }

  /** Fetches the request as it is now, so the choices and the version are current. */
  private async reload(): Promise<void> {
    try {
      const fresh = await firstValueFrom(this.api.get(this.request().id));
      this.request.set(fresh);
      this.target.set(onlyOne(allowedTargets(fresh.status)));
    } catch (error) {
      this.error.set(`Could not reload the request. ${describeError(error)}`);
    }
  }
}

function onlyOne(targets: RequestStatus[]): RequestStatus | null {
  return targets.length === 1 ? targets[0] : null;
}
