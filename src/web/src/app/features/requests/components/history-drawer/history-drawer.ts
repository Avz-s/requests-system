import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { firstValueFrom } from 'rxjs';
import { describeError } from '../../../../core/problem-details';
import { RequestsApiService } from '../../api/requests-api.service';
import { RequestDto, statusLabel } from '../../models/request';
import { StatusHistoryEntry } from '../../models/status-change';

export interface HistoryDrawerData {
  request: RequestDto;
}

/** The status history of one request (§3), newest first, in a panel on the right. */
@Component({
  selector: 'app-history-drawer',
  imports: [DatePipe, MatButtonModule, MatDialogModule, MatProgressBarModule],
  templateUrl: './history-drawer.html',
  styleUrl: './history-drawer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryDrawer {
  private readonly api = inject(RequestsApiService);

  protected readonly statusLabel = statusLabel;
  protected readonly request = inject<HistoryDrawerData>(MAT_DIALOG_DATA).request;
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  private readonly entries = signal<StatusHistoryEntry[] | null>(null);
  protected readonly newestFirst = computed(() => [...(this.entries() ?? [])].reverse());
  protected readonly loaded = computed(() => this.entries() !== null);

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      this.entries.set(await firstValueFrom(this.api.history(this.request.id)));
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }
}
