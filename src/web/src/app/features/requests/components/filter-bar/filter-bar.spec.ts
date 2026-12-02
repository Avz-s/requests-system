import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DEFAULT_QUERY, RequestFilters } from '../../models/request-query';
import { FilterBar } from './filter-bar';

describe('FilterBar', () => {
  let fixture: ComponentFixture<FilterBar>;
  let element: HTMLElement;
  let changes: Partial<RequestFilters>[];

  beforeEach(async () => {
    fixture = TestBed.createComponent(FilterBar);
    element = fixture.nativeElement as HTMLElement;
    changes = [];
    fixture.componentInstance.filtersChange.subscribe((change) => changes.push(change));
    fixture.componentRef.setInput('query', DEFAULT_QUERY);
    fixture.componentRef.setInput('searchText', '');
    fixture.componentRef.setInput('organizations', ['Carmel Logistics', 'Redwood Foods & Co']);
    await fixture.whenStable();
  });

  function organizationInput(): HTMLInputElement {
    return element.querySelector<HTMLInputElement>('.organization input')!;
  }

  async function type(input: HTMLInputElement, text: string): Promise<void> {
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('says when typed organization text is not applied, and applies an exact name on Enter', async () => {
    await type(organizationInput(), 'Carm');
    expect(element.textContent).toContain('Not applied: pick a name from the list.');
    expect(changes).toEqual([]);

    await type(organizationInput(), 'carmel logistics');
    expect(element.textContent).toContain('Not applied yet: press Enter.');
    organizationInput().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));

    expect(changes).toEqual([{ organizationName: 'Carmel Logistics' }]);
  });

  it('empties text that was never applied when the filters are cleared', async () => {
    await type(organizationInput(), 'Carm');

    fixture.componentRef.setInput('clearCount', 1);
    await fixture.whenStable();

    expect(organizationInput().value).toBe('');
    expect(element.textContent).not.toContain('Not applied');
  });

  it('keeps the date filter and explains, when a typed date does not parse', async () => {
    const from = element.querySelector<HTMLInputElement>('input.mat-start-date')!;
    from.value = 'not a date';
    from.dispatchEvent(new Event('input'));
    from.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(changes).toEqual([]);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Enter a date such as');
  });
});
