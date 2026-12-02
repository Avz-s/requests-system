import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PagedResult, RequestDto } from '../../models/request';
import { DEFAULT_QUERY } from '../../models/request-query';
import { Loadable } from '../../state/requests-store';
import { RangeLabelIntl } from './range-label';
import { RequestTable } from './request-table';

const ROW: RequestDto = {
  id: 7, title: 'מדפסת לא עובדת', organizationName: 'Acme', status: 'InProgress', priority: 'High',
  assignedTo: null, createdAt: '2026-11-30T08:05:00Z', updatedAt: '2026-12-01T10:00:00Z', version: 2,
};

function result(items: RequestDto[], totalCount = items.length): PagedResult<RequestDto> {
  return { items, page: 1, pageSize: 25, totalCount, totalPages: 1 };
}

describe('RequestTable', () => {
  let fixture: ComponentFixture<RequestTable>;
  let element: HTMLElement;

  async function render(state: Loadable<PagedResult<RequestDto>>, filtered = false): Promise<void> {
    fixture.componentRef.setInput('state', state);
    fixture.componentRef.setInput('query', DEFAULT_QUERY);
    fixture.componentRef.setInput('filtered', filtered);
    await fixture.whenStable();
  }

  beforeEach(() => {
    fixture = TestBed.createComponent(RequestTable);
    element = fixture.nativeElement as HTMLElement;
  });

  it('shows a progress bar while loading, and keeps the previous rows dimmed', async () => {
    await render({ loading: true, data: result([ROW]), error: null });

    expect(element.querySelector('mat-progress-bar')).not.toBeNull();
    expect(element.querySelector('.scroll.stale')).not.toBeNull();
    expect(element.querySelector('section')?.getAttribute('aria-busy')).toBe('true');
  });

  it('shows the rows with Hebrew text in its own direction and UTC dates', async () => {
    await render({ loading: false, data: result([ROW]), error: null });

    const title = element.querySelector('td.title .text');
    expect(title?.textContent?.trim()).toBe('מדפסת לא עובדת');
    expect(title?.getAttribute('dir')).toBe('auto');
    expect(element.textContent).toContain('In progress');
    expect(element.textContent).toContain('Unassigned');
    expect(element.textContent).toContain('2026-11-30 08:05');
    expect(element.querySelector('mat-progress-bar')).toBeNull();
  });

  it('explains an empty result and offers to clear the filters', async () => {
    let cleared = 0;
    fixture.componentInstance.clearFilters.subscribe(() => cleared++);
    await render({ loading: false, data: result([]), error: null }, true);

    expect(element.textContent).toContain('No requests match these filters.');
    element.querySelector<HTMLButtonElement>('.message button')!.click();
    expect(cleared).toBe(1);
  });

  it('shows the error with a retry button instead of the table', async () => {
    let retried = 0;
    fixture.componentInstance.retry.subscribe(() => retried++);
    await render({ loading: false, data: null, error: 'The server could not be reached.' });

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('The server could not be reached.');
    expect(element.querySelector('table')).toBeNull();
    element.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    expect(retried).toBe(1);
  });

  it('asks the server to sort when a column header is clicked', async () => {
    const sorts: unknown[] = [];
    fixture.componentInstance.sortChange.subscribe((sort) => sorts.push(sort));
    await render({ loading: false, data: result([ROW]), error: null });

    element.querySelector<HTMLElement>('th.mat-column-title .mat-sort-header-container')!.click();

    expect(sorts).toEqual([{ sortBy: 'title', sortDir: 'asc' }]);
  });

  it('keeps the last rows (dimmed) under the error, so a failed reload does not look like no data', async () => {
    await render({ loading: false, data: result([ROW], 6961), error: 'The server had a problem.' });

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('The rows below are from before.');
    expect(element.querySelector('.scroll.stale table')).not.toBeNull();
    expect(element.querySelector('#results-count')?.textContent).toContain('6,961 requests');
  });

  it('names the search in the empty state and can clear only the search', async () => {
    let clearedSearch = 0;
    fixture.componentInstance.clearSearch.subscribe(() => clearedSearch++);
    fixture.componentRef.setInput('state', { loading: false, data: result([]), error: null });
    fixture.componentRef.setInput('query', { ...DEFAULT_QUERY, search: 'zzzz', status: ['New'] });
    fixture.componentRef.setInput('filtered', true);
    await fixture.whenStable();

    expect(element.textContent).toContain('No requests match “zzzz” with these filters.');
    const clearSearch = [...element.querySelectorAll<HTMLButtonElement>('.message button')].find((b) => b.textContent?.includes('Clear search'));
    clearSearch!.click();
    expect(clearedSearch).toBe(1);
  });

  it('shows the selection bar, and a Completed request cannot be opened for a status change', async () => {
    let bulk = 0;
    const toggled: number[] = [];
    fixture.componentInstance.bulkChange.subscribe(() => bulk++);
    fixture.componentInstance.toggleRow.subscribe((id) => toggled.push(id));
    const done: RequestDto = { ...ROW, id: 8, status: 'Completed' };
    fixture.componentRef.setInput('selectedIds', new Set([7]));
    await render({ loading: false, data: result([ROW, done]), error: null });

    expect(element.querySelector('.selection')?.textContent).toContain('1 selected on this page');
    element.querySelector<HTMLButtonElement>('.selection button')!.click();
    expect(bulk).toBe(1);

    element.querySelectorAll<HTMLInputElement>('td.select input')[1].click();
    expect(toggled).toEqual([8]);

    const opened: number[] = [];
    fixture.componentInstance.changeStatus.subscribe((row) => opened.push(row.id));
    const statusButtons = element.querySelectorAll<HTMLButtonElement>('.status-button');
    expect(statusButtons).toHaveLength(1); // Completed is final: shown as text, not a button
    expect(statusButtons[0].getAttribute('aria-label')).toBe('Change status of request 7, now In progress');
    statusButtons[0].click();
    expect(opened).toEqual([7]);
  });

  it('jumps to a typed page, kept within the pages that exist', async () => {
    const pages: number[] = [];
    fixture.componentInstance.pageChange.subscribe((event) => pages.push(event.page));
    await render({ loading: false, data: result([ROW], 100), error: null });
    const box = element.querySelector<HTMLInputElement>('.jump input')!;

    box.value = '99';
    box.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));

    expect(pages).toEqual([4]);
    expect(box.value).toBe('4');
  });
});

describe('RangeLabelIntl', () => {
  const label = new RangeLabelIntl().getRangeLabel;

  it('uses thousands separators and never shows a range past the total', () => {
    expect(label(0, 25, 100000)).toBe('1 – 25 of 100,000');
    expect(label(3999, 25, 100000)).toBe('99,976 – 100,000 of 100,000');
    expect(label(4000, 25, 100000)).toBe('Page 4,001 is past the end (100,000)');
    expect(label(0, 25, 0)).toBe('0 of 0');
  });
});
