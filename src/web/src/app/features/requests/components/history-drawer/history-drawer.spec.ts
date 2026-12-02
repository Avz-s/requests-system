import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA } from '@angular/material/dialog';
import { Observable, of, throwError } from 'rxjs';
import { RequestsApiService } from '../../api/requests-api.service';
import { RequestDto } from '../../models/request';
import { StatusHistoryEntry } from '../../models/status-change';
import { HistoryDrawer } from './history-drawer';

const ROW = { id: 7, title: 'מדפסת', organizationName: 'Acme', status: 'Waiting' } as RequestDto;

describe('HistoryDrawer', () => {
  let answer: () => Observable<StatusHistoryEntry[]>;

  async function render(): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      providers: [
        { provide: RequestsApiService, useValue: { history: () => answer() } },
        { provide: MAT_DIALOG_DATA, useValue: { request: ROW } },
      ],
    });
    const fixture = TestBed.createComponent(HistoryDrawer);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the changes newest first, with who and when (UTC)', async () => {
    answer = () => of([
      { id: 1, previousStatus: 'New', newStatus: 'InProgress', changedAt: '2026-11-01T09:00:00Z', changedBy: 'Dana' },
      { id: 2, previousStatus: 'InProgress', newStatus: 'Waiting', changedAt: '2026-11-02T10:30:00Z', changedBy: 'יוסי כהן' },
    ]);
    const element = await render();

    const items = [...element.querySelectorAll('.timeline li')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim());
    expect(items[0]).toMatch(/^In progress\W*to Waiting/);
    expect(items[0]).toContain('2026-11-02 10:30 UTC · by יוסי כהן');
    expect(items[1]).toMatch(/^New\W*to In progress/);
  });

  it('says when there are no changes yet, and offers retry after an error', async () => {
    answer = () => of([]);
    expect((await render()).textContent).toContain('No status changes yet.');

    TestBed.resetTestingModule();
    answer = () => throwError(() => new HttpErrorResponse({ status: 0 }));
    const element = await render();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Could not load the history.');
    expect(element.querySelector('[role="alert"] button')?.textContent).toContain('Retry');
  });
});
