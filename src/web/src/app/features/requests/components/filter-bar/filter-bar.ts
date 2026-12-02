import {
  ChangeDetectionStrategy, Component, ElementRef, computed, effect, input, linkedSignal, output, signal, untracked,
  viewChild,
} from '@angular/core';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent, MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerInputEvent, MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectChange, MatSelectModule } from '@angular/material/select';
import { REQUEST_PRIORITIES, REQUEST_STATUSES, statusLabel } from '../../models/request';
import { DateField, RequestFilters, RequestQuery, SEARCH_MAX_LENGTH, SEARCH_MIN_LENGTH } from '../../models/request-query';
import { addDays, fromIsoDate, toIsoDate } from './dates';

/** Select value for "no handler"; cannot clash with a real name. */
const UNASSIGNED = '\u0000unassigned';
const MAX_ORGANIZATION_OPTIONS = 50;
const DATE_FORMAT_HINT = 'Enter a date such as 3/25/2026, or pick one.';

/**
 * Search and filters. Shows the current query and emits changes; the store applies them.
 * Text that is typed but not applied (an organization not picked yet, a date that does not parse)
 * is never shown as if it were a filter: the field says it is not applied.
 */
@Component({
  selector: 'app-filter-bar',
  imports: [
    MatAutocompleteModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatInputModule, MatSelectModule,
  ],
  providers: [provideNativeDateAdapter()],
  templateUrl: './filter-bar.html',
  styleUrl: './filter-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FilterBar {
  readonly query = input.required<RequestQuery>();
  readonly searchText = input.required<string>();
  readonly assignees = input<string[]>([]);
  readonly organizations = input<string[]>([]);
  readonly lookupsFailed = input(false);
  readonly filtered = input(false);
  /** Goes up on every "Clear filters" (from here or from the table), to empty unapplied text. */
  readonly clearCount = input(0);

  readonly searchChange = output<string>();
  readonly filtersChange = output<Partial<RequestFilters>>();
  readonly clear = output();

  protected readonly statuses = REQUEST_STATUSES;
  protected readonly priorities = REQUEST_PRIORITIES;
  protected readonly statusLabel = statusLabel;
  protected readonly unassigned = UNASSIGNED;
  protected readonly searchMin = SEARCH_MIN_LENGTH;
  protected readonly searchMax = SEARCH_MAX_LENGTH;

  private readonly form = viewChild.required<ElementRef<HTMLFormElement>>('form');
  private readonly organizationTrigger = viewChild.required(MatAutocompleteTrigger);

  /** On narrow screens the filters other than search fold away behind a button. */
  protected readonly expanded = signal(false);

  protected readonly searchTooShort = computed(() => {
    const length = this.searchText().trim().length;
    return length > 0 && length < SEARCH_MIN_LENGTH;
  });

  protected readonly assigneeValue = computed(() => (this.query().unassigned ? UNASSIGNED : (this.query().assignedTo ?? null)));

  /** Filters besides the search, for the "Filters (n)" button on narrow screens. */
  protected readonly activeCount = computed(() => {
    const q = this.query();
    return [q.status.length, q.priority.length, q.assignedTo || q.unassigned, q.organizationName, q.dateFrom || q.dateTo]
      .filter(Boolean).length;
  });

  /** What is in the Organization box; follows the applied value when that changes (back button, clear). */
  protected readonly organizationText = linkedSignal(() => this.query().organizationName ?? '');
  protected readonly organizationOptions = computed(() => {
    const text = this.organizationText().trim().toLocaleLowerCase();
    return this.organizations()
      .filter((name) => !text || name.toLocaleLowerCase().includes(text))
      .slice(0, MAX_ORGANIZATION_OPTIONS);
  });
  protected readonly organizationPending = computed(() => {
    const text = this.organizationText().trim();
    return text.length > 0 && text !== (this.query().organizationName ?? '');
  });
  protected readonly organizationMatch = computed(() => this.exactOrganization(this.organizationText()));

  protected readonly dateError = signal<string | null>(null);
  protected readonly fromDate = computed(() => fromIsoDate(this.query().dateFrom));
  /** The API's dateTo is exclusive; the field shows the last included day. */
  protected readonly toDate = computed(() => addDays(fromIsoDate(this.query().dateTo), -1));

  constructor() {
    effect(() => {
      if (this.clearCount() > 0) {
        untracked(() => this.resetInputs());
      }
    });
  }

  protected onClear(): void {
    this.resetInputs();
    this.clear.emit();
  }

  protected onAssignee(change: MatSelectChange): void {
    const value = change.value as string | null;
    this.filtersChange.emit(
      value === UNASSIGNED ? { unassigned: true, assignedTo: undefined } : { unassigned: false, assignedTo: value ?? undefined },
    );
  }

  protected onOrganizationInput(text: string): void {
    this.organizationText.set(text);
    if (!text.trim() && this.query().organizationName) {
      this.filtersChange.emit({ organizationName: undefined });
    }
  }

  protected onOrganizationSelected(event: MatAutocompleteSelectedEvent): void {
    this.organizationText.set(event.option.value as string);
    this.filtersChange.emit({ organizationName: event.option.value as string });
  }

  /** Enter or leaving the field applies the text when it names an organization exactly (any case). */
  protected commitOrganization(event?: Event): void {
    if (event && this.organizationTrigger().activeOption) {
      return; // Enter picks the highlighted option; optionSelected applies it.
    }

    const match = this.organizationMatch();
    if (match && match !== this.query().organizationName) {
      this.organizationText.set(match);
      this.filtersChange.emit({ organizationName: match });
    }
  }

  protected onDateField(change: MatSelectChange): void {
    this.filtersChange.emit({ dateField: change.value as DateField });
  }

  protected onFrom(event: MatDatepickerInputEvent<Date>): void {
    if (this.dateIsValid(event)) {
      this.filtersChange.emit({ dateFrom: toIsoDate(event.value) });
    }
  }

  protected onTo(event: MatDatepickerInputEvent<Date>): void {
    if (this.dateIsValid(event)) {
      this.filtersChange.emit({ dateTo: toIsoDate(addDays(event.value, 1)) });
    }
  }

  /** A date that does not parse keeps the applied filter and says so, instead of silently removing it. */
  private dateIsValid(event: MatDatepickerInputEvent<Date>): boolean {
    const typed = (event.targetElement as HTMLInputElement).value.trim();
    const valid = event.value !== null || typed === '';
    this.dateError.set(valid ? null : DATE_FORMAT_HINT);
    return valid;
  }

  private exactOrganization(text: string): string | undefined {
    const wanted = text.trim().toLocaleLowerCase();
    return wanted ? this.organizations().find((name) => name.toLocaleLowerCase() === wanted) : undefined;
  }

  private resetInputs(): void {
    this.form().nativeElement.reset();
    this.organizationText.set('');
    this.dateError.set(null);
  }
}
