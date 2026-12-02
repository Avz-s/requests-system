import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import {
  BehaviorSubject, Observable, Subject, catchError, combineLatest, debounceTime, distinctUntilChanged,
  filter, map, of, shareReplay, startWith, switchMap,
} from 'rxjs';
import { describeError } from '../../../core/problem-details';
import { RequestsApiService } from '../api/requests-api.service';
import { PagedResult, RequestDto } from '../models/request';
import {
  DEFAULT_QUERY, RequestFilters, RequestQuery, SEARCH_MIN_LENGTH, SEARCH_MAX_LENGTH, SortDir, SortField,
  filtersOf, isCanonical, parseQuery, sameParams, toParams,
} from '../models/request-query';
import { RequestSummary } from '../models/summary';

/** A server call's state. `data` keeps the last good answer while the next one loads. */
export interface Loadable<T> {
  loading: boolean;
  data: T | null;
  error: string | null;
}

/** A lookup list for the filters; `failed` lets the filter bar say so instead of looking empty. */
export interface Lookup {
  names: string[];
  failed: boolean;
}

export const SEARCH_DEBOUNCE_MS = 300;

/**
 * State of the requests page. The URL's query parameters are the source of truth: every
 * change navigates, and the list and summary follow the URL. So the back button, reload and
 * shared links all work. Searching, filtering, sorting and paging all happen on the server (Q11–Q14).
 * - Search waits for a 300 ms pause; other filters apply at once. Any filter change goes to page 1.
 * - switchMap drops the older call when a newer query arrives, so a slow, stale answer never
 *   replaces a newer one. catchError sits inside it, so one failed call does not stop the stream.
 * - The summary reloads only when the filters change, not on sorting or paging.
 * - A failed call keeps the last good answer on screen (dimmed) next to the error.
 * - A URL with values the page cannot apply is rewritten (replaceUrl) to what is applied.
 * Provided by the page component, so it lives as long as the page.
 */
@Injectable()
export class RequestsStore {
  private readonly api = inject(RequestsApiService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly reload$ = new BehaviorSubject<void>(undefined);
  private readonly searchInput$ = new Subject<string>();

  private readonly query$: Observable<RequestQuery> = this.route.queryParams.pipe(
    map(parseQuery),
    distinctUntilChanged(sameParams),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  readonly query = toSignal(this.query$, { initialValue: DEFAULT_QUERY });

  /** What is in the search box, which may differ from the applied search while typing. */
  readonly searchText = signal('');

  readonly list = signal<Loadable<PagedResult<RequestDto>>>({ loading: true, data: null, error: null });
  readonly summary = signal<Loadable<RequestSummary>>({ loading: true, data: null, error: null });

  readonly assignees = toSignal(lookup(this.api.assignees()), { initialValue: EMPTY_LOOKUP });
  readonly organizations = toSignal(lookup(this.api.organizations()), { initialValue: EMPTY_LOOKUP });
  readonly lookupsFailed = computed(() => this.assignees().failed || this.organizations().failed);

  /** Goes up on every "Clear filters", so the filter bar also empties text it never applied. */
  readonly clearCount = signal(0);

  /**
   * Selected rows for a bulk change: on the current page only (Q27). Cleared whenever the query
   * changes and after a bulk change, so every selected row is on screen with the version shown.
   */
  readonly selectedIds = signal<ReadonlySet<number>>(new Set());
  readonly selectedRows = computed(() => (this.list().data?.items ?? []).filter((row) => this.selectedIds().has(row.id)));

  constructor() {
    const destroyRef = inject(DestroyRef);

    this.route.queryParams.pipe(takeUntilDestroyed(destroyRef)).subscribe((params) => {
      if (!isCanonical(params)) {
        void this.router.navigate([], {
          relativeTo: this.route, queryParams: toParams(parseQuery(params)), replaceUrl: true,
        });
      }
    });

    combineLatest([this.query$, this.reload$])
      .pipe(
        switchMap(([query]) => this.load(this.api.list(query))),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((next) => this.list.update((state) => keepDataWhileLoading(state, next)));

    const filters$ = this.query$.pipe(map(filtersOf), distinctUntilChanged(sameParams));
    combineLatest([filters$, this.reload$])
      .pipe(
        switchMap(([filters]) => this.load(this.api.summary(filters))),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((next) => this.summary.update((state) => keepDataWhileLoading(state, next)));

    this.query$.pipe(takeUntilDestroyed(destroyRef)).subscribe((query) => {
      this.searchText.set(query.search ?? '');
      this.clearSelection();
    });

    // 1–2 characters are not a valid search (Q12): keep the current results until there are 3.
    this.searchInput$
      .pipe(
        map((text) => text.trim().slice(0, SEARCH_MAX_LENGTH)),
        filter((text) => text.length === 0 || text.length >= SEARCH_MIN_LENGTH),
        debounceTime(SEARCH_DEBOUNCE_MS),
        filter((text) => text !== (this.query().search ?? '')),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((search) => this.navigate({ ...this.query(), search: search || undefined, page: 1 }));
  }

  setSearch(text: string): void {
    this.searchText.set(text);
    this.searchInput$.next(text);
  }

  setFilters(changes: Partial<RequestFilters>): void {
    this.navigate({ ...this.query(), ...changes, page: 1 });
  }

  clearFilters(): void {
    const { sortBy, sortDir, pageSize } = this.query();
    this.searchText.set('');
    this.clearCount.update((count) => count + 1);
    this.navigate({ ...DEFAULT_QUERY, sortBy, sortDir, pageSize });
  }

  /** Removes only the search and keeps the other filters. */
  clearSearch(): void {
    this.searchText.set('');
    this.navigate({ ...this.query(), search: undefined, page: 1 });
  }

  setSort(sortBy: SortField, sortDir: SortDir): void {
    this.navigate({ ...this.query(), sortBy, sortDir, page: 1 });
  }

  setPage(page: number, pageSize: number): void {
    this.navigate({ ...this.query(), page, pageSize });
  }

  toggleSelected(id: number): void {
    const next = new Set(this.selectedIds());
    if (!next.delete(id)) {
      next.add(id);
    }

    this.selectedIds.set(next);
  }

  /** Selects every row on the page, or none when all are already selected. */
  toggleAllSelected(): void {
    const ids = (this.list().data?.items ?? []).map((row) => row.id);
    const allSelected = ids.length > 0 && ids.every((id) => this.selectedIds().has(id));
    this.selectedIds.set(new Set(allSelected ? [] : ids));
  }

  clearSelection(): void {
    if (this.selectedIds().size > 0) {
      this.selectedIds.set(new Set());
    }
  }

  /** Fetches the list and summary again for the same query (retry, or after a change). */
  reload(): void {
    this.reload$.next();
  }

  private navigate(query: RequestQuery): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: toParams(query) });
  }

  private load<T>(call: Observable<T>): Observable<Loadable<T>> {
    return call.pipe(
      map((data): Loadable<T> => ({ loading: false, data, error: null })),
      catchError((error: unknown) => of<Loadable<T>>({ loading: false, data: null, error: describeError(error) })),
      startWith<Loadable<T>>({ loading: true, data: null, error: null }),
    );
  }
}

const EMPTY_LOOKUP: Lookup = { names: [], failed: false };

function lookup(call: Observable<string[]>): Observable<Lookup> {
  return call.pipe(
    map((names): Lookup => ({ names, failed: false })),
    catchError(() => of<Lookup>({ names: [], failed: true })),
  );
}

/**
 * While loading, and after a failed call, keep showing the previous answer (dimmed) instead of
 * an empty table; the error is shown next to it.
 */
function keepDataWhileLoading<T>(current: Loadable<T>, next: Loadable<T>): Loadable<T> {
  return next.loading || next.error ? { ...next, data: current.data } : next;
}
