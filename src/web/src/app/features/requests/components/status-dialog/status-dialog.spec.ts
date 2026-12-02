import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { Observable, of, throwError } from 'rxjs';
import { UserNameService } from '../../../../core/user-name/user-name.service';
import { RequestsApiService } from '../../api/requests-api.service';
import { RequestDto } from '../../models/request';
import { StatusDialog, StatusDialogResult } from './status-dialog';

const ROW: RequestDto = {
  id: 7, title: 'מדפסת לא עובדת', organizationName: 'Acme', status: 'InProgress', priority: 'High',
  assignedTo: null, createdAt: '2026-11-30T08:05:00Z', updatedAt: '2026-12-01T10:00:00Z', version: 2,
};

describe('StatusDialog', () => {
  let fixture: ComponentFixture<StatusDialog>;
  let element: HTMLElement;
  let patches: { id: number; newStatus: string; expectedVersion: number }[];
  let patchAnswer: () => Observable<RequestDto>;
  let current: RequestDto;
  let closed: StatusDialogResult[];
  let name: string | null;

  beforeEach(async () => {
    patches = [];
    closed = [];
    name = 'Dana';
    current = ROW;
    patchAnswer = () => of({ ...ROW, status: 'Waiting', version: 3 });
    const api: Partial<RequestsApiService> = {
      changeStatus: (id, newStatus, expectedVersion) => {
        patches.push({ id, newStatus, expectedVersion });
        return patchAnswer();
      },
      get: () => of(current),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: RequestsApiService, useValue: api },
        { provide: UserNameService, useValue: { require: () => Promise.resolve(name) } },
        { provide: MatDialogRef, useValue: { disableClose: false, close: (r: StatusDialogResult) => closed.push(r) } },
        { provide: MAT_DIALOG_DATA, useValue: { request: ROW } },
      ],
    });
    fixture = TestBed.createComponent(StatusDialog);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  function options(): string[] {
    return [...element.querySelectorAll('mat-radio-button')].map((o) => o.textContent!.trim());
  }

  async function choose(label: string): Promise<void> {
    const radio = [...element.querySelectorAll<HTMLElement>('mat-radio-button')].find((o) => o.textContent?.includes(label));
    radio!.querySelector<HTMLInputElement>('input')!.click();
    await fixture.whenStable();
  }

  async function save(): Promise<void> {
    const button = [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Save'));
    button!.click();
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  }

  it('offers only the allowed moves and saves with the version that was shown', async () => {
    expect(options()).toEqual(['Waiting', 'Completed']);

    await choose('Waiting');
    await save();

    expect(patches).toEqual([{ id: 7, newStatus: 'Waiting', expectedVersion: 2 }]);
    expect(closed).toEqual([{ updated: { ...ROW, status: 'Waiting', version: 3 }, changed: true }]);
  });

  it('on 409 explains, reloads the request and lets the user choose again, without retrying', async () => {
    patchAnswer = () => throwError(() => new HttpErrorResponse({ status: 409 }));
    current = { ...ROW, status: 'Waiting', version: 3 };

    await choose('Completed');
    await save();

    expect(patches).toHaveLength(1);
    expect(closed).toEqual([]);
    expect(element.querySelector('.notice')?.textContent).toContain('Someone else changed this request');
    expect(element.querySelector('.notice')?.textContent).toContain('It is now Waiting');
    expect(options()).toEqual(['In progress']);

    patchAnswer = () => of({ ...current, status: 'InProgress', version: 4 });
    await save();
    expect(patches[1]).toEqual({ id: 7, newStatus: 'InProgress', expectedVersion: 3 });
  });

  it('tells the page the row is stale when closed after a conflict', async () => {
    patchAnswer = () => throwError(() => new HttpErrorResponse({ status: 422 }));
    current = { ...ROW, status: 'Completed', version: 3 };
    await choose('Waiting');
    await save();

    expect(element.textContent).toContain('Completed is final');
    [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Close'))!.click();
    expect(closed).toEqual([{ updated: null, changed: true }]);
  });

  it('sends nothing when the user cancels the name dialog', async () => {
    name = null;
    await choose('Waiting');
    await save();

    expect(patches).toEqual([]);
  });
});
