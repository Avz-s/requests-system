import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RequestFilters } from '../../models/request-query';
import { RequestSummary } from '../../models/summary';
import { Loadable } from '../../state/requests-store';
import { SummaryPanel } from './summary-panel';

const SUMMARY: RequestSummary = {
  total: 100000,
  byStatus: [
    { status: 'New', count: 20087 }, { status: 'InProgress', count: 30076 },
    { status: 'Waiting', count: 14705 }, { status: 'Completed', count: 35132 },
  ],
  openByPriority: [{ priority: 'Low', count: 19387 }, { priority: 'Medium', count: 32496 }, { priority: 'High', count: 12985 }],
  topAssigneesByOpen: [{ assignedTo: 'נועה לוי', openCount: 8103 }],
};

describe('SummaryPanel', () => {
  let fixture: ComponentFixture<SummaryPanel>;
  let element: HTMLElement;
  let applied: Partial<RequestFilters>[];

  async function render(state: Loadable<RequestSummary>): Promise<void> {
    fixture.componentRef.setInput('state', state);
    await fixture.whenStable();
  }

  function button(text: string): HTMLButtonElement {
    return [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes(text))!;
  }

  beforeEach(() => {
    try {
      localStorage.clear();
    } catch {
      // not available: the panel starts collapsed either way
    }
    fixture = TestBed.createComponent(SummaryPanel);
    element = fixture.nativeElement as HTMLElement;
    applied = [];
    fixture.componentInstance.applyFilter.subscribe((filters) => applied.push(filters));
  });

  it('keeps its figures in place with dashes before the first answer, so the page does not jump', async () => {
    await render({ loading: true, data: null, error: null });

    expect(element.querySelectorAll('.strip .figure')).toHaveLength(6);
    expect(element.querySelector('.strip .value')?.textContent?.trim()).toBe('–');
    expect(button('Open').disabled).toBe(true);
  });

  it('shows the totals, and selecting a count filters the table by it', async () => {
    await render({ loading: false, data: SUMMARY, error: null });

    expect(element.textContent).toContain('100,000');
    expect(element.textContent).toContain('64,868'); // open = not Completed
    button('Waiting').click();
    button('Open').click();

    expect(applied).toEqual([{ status: ['Waiting'] }, { status: ['New', 'InProgress', 'Waiting'] }]);
  });

  it('shows the details on request; a handler count shows that handler\'s open requests', async () => {
    await render({ loading: false, data: SUMMARY, error: null });
    expect(element.querySelector('#summary-details')).toBeNull();

    button('Show details').click();
    await fixture.whenStable();
    button('נועה לוי').click();

    expect(applied).toEqual([{ status: ['New', 'InProgress', 'Waiting'], assignedTo: 'נועה לוי', unassigned: false }]);
  });
});
