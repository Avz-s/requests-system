import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, NavigationExtras, Params, Router } from '@angular/router';
import { BehaviorSubject, Observable, Subscriber, of, throwError } from 'rxjs';
import { RequestsApiService } from '../api/requests-api.service';
import { PagedResult, RequestDto } from '../models/request';
import { RequestFilters, RequestQuery } from '../models/request-query';
import { RequestSummary } from '../models/summary';
import { RequestsStore, SEARCH_DEBOUNCE_MS } from './requests-store';

/** One pending HTTP call: the test decides when and how it answers, and sees if it was cancelled. */
class PendingCall<T, A> {
  cancelled = false;
  private finished = false;
  private subscriber?: Subscriber<T>;
  readonly observable = new Observable<T>((subscriber) => {
    this.subscriber = subscriber;
    return () => {
      // Teardown runs on completion too; only an unsubscribe before an answer is a cancel.
      this.cancelled ||= !this.finished;
    };
  });

  constructor(readonly args: A) {}

  respond(value: T): void {
    this.finished = true;
    this.subscriber?.next(value);
    this.subscriber?.complete();
  }

  fail(status = 500): void {
    this.finished = true;
    this.subscriber?.error(new HttpErrorResponse({ status }));
  }
}

function page(...ids: number[]): PagedResult<RequestDto> {
  return { items: ids.map((id) => ({ id }) as RequestDto), page: 1, pageSize: 25, totalCount: ids.length, totalPages: 1 };
}

describe('RequestsStore', () => {
  let url$: BehaviorSubject<Params>;
  let listCalls: PendingCall<PagedResult<RequestDto>, RequestQuery>[];
  let summaryCalls: PendingCall<RequestSummary, RequestFilters>[];
  let store: RequestsStore;
  let lastNavigation: NavigationExtras | undefined;

  function createStore(initialUrl: Params = {}, options: { assigneesFail?: boolean } = {}): void {
    url$ = new BehaviorSubject<Params>(initialUrl);
    listCalls = [];
    summaryCalls = [];
    lastNavigation = undefined;
    const api: Partial<RequestsApiService> = {
      list: (query) => track(listCalls, query),
      summary: (filters) => track(summaryCalls, filters),
      assignees: () => (options.assigneesFail ? throwError(() => new HttpErrorResponse({ status: 500 })) : of([])),
      organizations: () => of([]),
    };
    const router: Partial<Router> = {
      navigate: (_: unknown[], extras?: NavigationExtras) => {
        lastNavigation = extras;
        url$.next(asUrlParams(extras?.queryParams ?? {}));
        return Promise.resolve(true);
      },
    };
    TestBed.configureTestingModule({
      providers: [
        RequestsStore,
        { provide: RequestsApiService, useValue: api },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { queryParams: url$ } },
      ],
    });
    store = TestBed.inject(RequestsStore);
  }

  function track<T, A>(calls: PendingCall<T, A>[], args: A): Observable<T> {
    const call = new PendingCall<T, A>(args);
    calls.push(call);
    return call.observable;
  }

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('loads the list and summary for the query in the URL', () => {
    createStore({ status: 'Waiting', page: '2', sortBy: 'title', sortDir: 'asc' });

    expect(listCalls).toHaveLength(1);
    expect(listCalls[0].args).toMatchObject({ status: ['Waiting'], page: 2, sortBy: 'title', sortDir: 'asc' });
    expect(summaryCalls[0].args).toMatchObject({ status: ['Waiting'] });
    expect(store.list().loading).toBe(true);

    listCalls[0].respond(page(7));
    expect(store.list()).toEqual({ loading: false, data: page(7), error: null });
  });

  it('waits for a pause in typing before searching, then sends one call', () => {
    createStore();
    listCalls[0].respond(page(1));

    store.setSearch('o');
    store.setSearch('or');
    store.setSearch('ord');
    store.setSearch('orde');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS - 1);
    expect(listCalls).toHaveLength(1);

    vi.advanceTimersByTime(1);
    expect(listCalls).toHaveLength(2);
    expect(listCalls[1].args.search).toBe('orde');
    expect(store.searchText()).toBe('orde');
  });

  it('cancels the older search when a newer one starts, so a stale answer never shows', () => {
    createStore();
    store.setSearch('printer');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    const older = listCalls.at(-1)!;

    store.setSearch('printers');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    const newer = listCalls.at(-1)!;

    expect(older.args.search).toBe('printer');
    expect(older.cancelled).toBe(true);
    expect(newer.cancelled).toBe(false);
    newer.respond(page(42));
    older.respond(page(1)); // too late: nobody listens any more
    expect(store.list().data).toEqual(page(42));
  });

  it('ignores 1–2 characters, and clearing the box removes the search', () => {
    createStore({ search: 'printer' });

    store.setSearch('pr');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    expect(listCalls).toHaveLength(1);

    store.setSearch('');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    expect(listCalls).toHaveLength(2);
    expect(listCalls[1].args.search).toBeUndefined();
  });

  it('shows an error, and the next change still loads (the stream survives the error)', () => {
    createStore();
    listCalls[0].fail(500);
    expect(store.list()).toMatchObject({ loading: false, data: null });
    expect(store.list().error).toBeTruthy();

    store.setFilters({ priority: ['High'] });
    listCalls[1].respond(page(3));
    expect(store.list()).toEqual({ loading: false, data: page(3), error: null });
  });

  it('retries the same query on reload', () => {
    createStore({ status: 'New' });
    listCalls[0].fail(0);

    store.reload();

    expect(listCalls).toHaveLength(2);
    expect(listCalls[1].args.status).toEqual(['New']);
  });

  it('goes back to page 1 when a filter, the search or the sort changes', () => {
    createStore({ page: '4' });

    store.setFilters({ status: ['Completed'] });
    expect(url$.value).toEqual({ status: ['Completed'] });

    store.setPage(4, 25);
    store.setSort('priority', 'asc');
    expect(url$.value).toEqual({ status: ['Completed'], sortBy: 'priority', sortDir: 'asc' });

    store.setPage(4, 25);
    store.setSearch('printer');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    expect(url$.value['page']).toBeUndefined();
  });

  it('reloads the summary only when the filters change, not on sorting or paging', () => {
    createStore();

    store.setPage(2, 25);
    store.setSort('title', 'asc');
    expect(listCalls).toHaveLength(3);
    expect(summaryCalls).toHaveLength(1);

    store.setFilters({ unassigned: true });
    expect(summaryCalls).toHaveLength(2);
    expect(summaryCalls[1].args.unassigned).toBe(true);
  });

  it('keeps sorting and page size when clearing the filters', () => {
    createStore({ status: 'New', search: 'printer', sortBy: 'title', pageSize: '50', page: '3' });

    store.clearFilters();

    expect(url$.value).toEqual({ sortBy: 'title', pageSize: '50' });
  });

  it('keeps the last good page next to the error when a later call fails', () => {
    createStore();
    listCalls[0].respond(page(1, 2));

    store.reload();
    listCalls[1].fail(500);

    expect(store.list().data).toEqual(page(1, 2));
    expect(store.list().error).toBe('The server had a problem. Try again in a moment.');
  });

  it('rewrites a URL holding values the page cannot apply, without a new history entry', () => {
    createStore({ search: 'ab', status: ['New', 'Nonsense'] });

    expect(url$.value).toEqual({ status: ['New'] });
    expect(lastNavigation?.replaceUrl).toBe(true);
    expect(listCalls).toHaveLength(1);
  });

  it('empties typed text on clear, and clearing the search keeps the other filters', () => {
    createStore({ status: 'New', search: 'printer' });

    store.clearSearch();
    expect(url$.value).toEqual({ status: ['New'] });
    expect(store.searchText()).toBe('');

    store.setSearch('pr');
    store.clearFilters();
    expect(store.searchText()).toBe('');
    expect(store.clearCount()).toBe(1);
  });

  it('selects rows on the current page only, and clears the selection when the query changes (Q27)', () => {
    createStore();
    listCalls[0].respond(page(1, 2, 3));

    store.toggleSelected(2);
    expect(store.selectedRows().map((row) => row.id)).toEqual([2]);
    store.toggleAllSelected();
    expect([...store.selectedIds()]).toEqual([1, 2, 3]);
    store.toggleAllSelected();
    expect(store.selectedIds().size).toBe(0);

    store.toggleSelected(3);
    store.setPage(2, 25);
    expect(store.selectedIds().size).toBe(0);
  });

  it('says when a lookup list could not be loaded, instead of showing an empty list', () => {
    createStore({}, { assigneesFail: true });

    expect(store.assignees()).toEqual({ names: [], failed: true });
    expect(store.lookupsFailed()).toBe(true);
  });
});

/** What a real router gives back after navigating: every value as a string (or list of strings). */
function asUrlParams(params: Params): Params {
  return Object.fromEntries(
    Object.entries(params).map(([key, value]) => [key, Array.isArray(value) ? value.map(String) : String(value)]),
  );
}
