import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { UserNameService } from '../../../../core/user-name/user-name.service';
import { RequestsApiService } from '../../api/requests-api.service';
import { RequestDto, RequestStatus } from '../../models/request';
import { BulkStatusItem, BulkStatusResult } from '../../models/status-change';
import { BulkStatusDialog } from './bulk-status-dialog';

function row(id: number, status: RequestStatus, version = 1): RequestDto {
  return {
    id, title: `Request ${id}`, organizationName: 'Acme', status, priority: 'Low',
    assignedTo: null, createdAt: '2026-11-30T08:05:00Z', updatedAt: '2026-12-01T10:00:00Z', version,
  };
}

describe('BulkStatusDialog', () => {
  let fixture: ComponentFixture<BulkStatusDialog>;
  let element: HTMLElement;
  let sent: { newStatus: RequestStatus; items: BulkStatusItem[] }[];
  let closed: boolean[];

  const RESULT: BulkStatusResult = {
    total: 4, updated: 1, notFound: 1, conflicts: 1, invalidTransitions: 1,
    items: [
      { requestId: 1, kind: 'Updated', request: row(1, 'InProgress', 2), allowedTargets: ['Waiting', 'Completed'] },
      { requestId: 2, kind: 'Conflict', request: row(2, 'Waiting', 5), allowedTargets: ['InProgress'] },
      { requestId: 3, kind: 'InvalidTransition', request: row(3, 'Completed'), allowedTargets: [] },
      { requestId: 4, kind: 'NotFound', request: null, allowedTargets: [] },
    ],
  };

  beforeEach(async () => {
    sent = [];
    closed = [];
    const api: Partial<RequestsApiService> = {
      bulkStatus: (newStatus, items) => {
        sent.push({ newStatus, items });
        return of(RESULT);
      },
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: RequestsApiService, useValue: api },
        { provide: UserNameService, useValue: { require: () => Promise.resolve('Dana') } },
        { provide: MatDialogRef, useValue: { disableClose: false, close: (r: boolean) => closed.push(r) } },
        { provide: MAT_DIALOG_DATA, useValue: { requests: [row(1, 'New'), row(2, 'New', 4), row(3, 'Completed'), row(4, 'New')] } },
      ],
    });
    fixture = TestBed.createComponent(BulkStatusDialog);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  function button(text: string): HTMLButtonElement {
    return [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes(text))!;
  }

  it('offers the statuses some selected request can move to, and warns about the others', async () => {
    const options = [...element.querySelectorAll('mat-radio-button')].map((o) => o.textContent!.trim());
    expect(options).toEqual(['In progress']); // New → In progress; Completed → nothing

    element.querySelector<HTMLInputElement>('mat-radio-button input')!.click();
    await fixture.whenStable();

    expect(element.querySelector('.warning')?.textContent).toContain('1 of 4 cannot move to In progress');
  });

  it('sends every selected request with its version, and shows a result per item', async () => {
    element.querySelector<HTMLInputElement>('mat-radio-button input')!.click();
    await fixture.whenStable();
    button('Change 4').click();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();

    expect(sent).toEqual([{
      newStatus: 'InProgress',
      items: [{ id: 1, expectedVersion: 1 }, { id: 2, expectedVersion: 4 }, { id: 3, expectedVersion: 1 }, { id: 4, expectedVersion: 1 }],
    }]);
    expect(element.querySelector('.totals')?.textContent).toContain('1 of 4 updated.');
    const lines = [...element.querySelectorAll('.results li')].map((li) => li.querySelector('.outcome')!.textContent!.trim());
    expect(lines).toEqual([
      'Updated to In progress',
      'Not changed: someone else changed it first (now Waiting)',
      'Not allowed from Completed',
      'Not changed: it no longer exists',
    ]);

    button('Close').click();
    expect(closed).toEqual([true]);
  });
});
