import { Params } from '@angular/router';
import { REQUEST_PRIORITIES, REQUEST_STATUSES, RequestPriority, RequestStatus } from './request';

export const SORT_FIELDS = ['createdAt', 'updatedAt', 'priority', 'status', 'title'] as const;
export type SortField = (typeof SORT_FIELDS)[number];
export type SortDir = 'asc' | 'desc';
export type DateField = 'createdAt' | 'updatedAt';

export const PAGE_SIZES = [25, 50, 100] as const;
export const SEARCH_MIN_LENGTH = 3;
export const SEARCH_MAX_LENGTH = 100;

/** What narrows the rows. Shared by the list and the summary. */
export interface RequestFilters {
  search?: string;
  status: RequestStatus[];
  priority: RequestPriority[];
  assignedTo?: string;
  unassigned: boolean;
  organizationName?: string;
  dateField: DateField;
  /** YYYY-MM-DD, inclusive, UTC (Q11a). */
  dateFrom?: string;
  /** YYYY-MM-DD, exclusive, UTC (Q11a). The filter bar shows the day before as "To". */
  dateTo?: string;
}

/** The full list query. Names match the API's query parameters, and the URL uses them too. */
export interface RequestQuery extends RequestFilters {
  sortBy: SortField;
  sortDir: SortDir;
  page: number;
  pageSize: number;
}

export const DEFAULT_QUERY: RequestQuery = {
  status: [],
  priority: [],
  unassigned: false,
  dateField: 'createdAt',
  sortBy: 'createdAt',
  sortDir: 'desc',
  page: 1,
  pageSize: 25,
};

/**
 * Reads the URL. Anything invalid (someone edited the URL) falls back to the default
 * instead of producing a 400, so a bad link still opens a working page.
 */
export function parseQuery(params: Params): RequestQuery {
  const text = (name: string) => {
    const value = single(params[name])?.trim();
    return value ? value : undefined;
  };
  const search = text('search');
  const page = Number(single(params['page']));
  const pageSize = Number(single(params['pageSize']));
  const unassigned = single(params['unassigned']) === 'true';
  return {
    search: search && search.length >= SEARCH_MIN_LENGTH ? search.slice(0, SEARCH_MAX_LENGTH) : undefined,
    status: list(params['status']).filter((s): s is RequestStatus => (REQUEST_STATUSES as readonly string[]).includes(s)),
    priority: list(params['priority']).filter((p): p is RequestPriority => (REQUEST_PRIORITIES as readonly string[]).includes(p)),
    assignedTo: unassigned ? undefined : text('assignedTo'),
    unassigned,
    organizationName: text('organizationName'),
    dateField: single(params['dateField']) === 'updatedAt' ? 'updatedAt' : 'createdAt',
    dateFrom: isoDate(text('dateFrom')),
    dateTo: isoDate(text('dateTo')),
    sortBy: oneOf(SORT_FIELDS, single(params['sortBy'])) ?? DEFAULT_QUERY.sortBy,
    sortDir: single(params['sortDir']) === 'asc' ? 'asc' : 'desc',
    page: Number.isInteger(page) && page >= 1 ? page : 1,
    pageSize: (PAGE_SIZES as readonly number[]).includes(pageSize) ? pageSize : DEFAULT_QUERY.pageSize,
  };
}

/** For the URL and the API: only values that differ from the defaults. */
export function toParams(query: Partial<RequestQuery>): Params {
  const params: Params = {};
  for (const [key, value] of Object.entries(query)) {
    const fallback = DEFAULT_QUERY[key as keyof RequestQuery];
    if (value === undefined || value === '' || value === fallback || (Array.isArray(value) && value.length === 0)) {
      continue;
    }

    params[key] = value;
  }

  return params;
}

export function filtersOf(query: RequestQuery): RequestFilters {
  const { search, status, priority, assignedTo, unassigned, organizationName, dateField, dateFrom, dateTo } = query;
  return { search, status, priority, assignedTo, unassigned, organizationName, dateField, dateFrom, dateTo };
}

export function hasFilters(filters: RequestFilters): boolean {
  return Object.keys(toParams({ ...filters, dateField: 'createdAt' })).length > 0;
}

/** Same values, ignoring key order and defaults. */
export function sameParams<T extends Partial<RequestQuery>>(a: T, b: T): boolean {
  return JSON.stringify(sorted(toParams(a))) === JSON.stringify(sorted(toParams(b)));
}

/**
 * True when the URL holds exactly what the page applies. False when something was dropped or
 * fixed while parsing (for example `search=ab`, or an unknown status), so the URL should be
 * rewritten to match the screen.
 */
export function isCanonical(params: Params): boolean {
  return JSON.stringify(asStrings(params)) === JSON.stringify(asStrings(toParams(parseQuery(params))));
}

function asStrings(params: Params): [string, string[]][] {
  return sorted(params).map(([key, value]) => [key, (Array.isArray(value) ? value : [value]).map(String)]);
}

function sorted(params: Params): [string, unknown][] {
  return Object.entries(params).sort(([x], [y]) => x.localeCompare(y));
}

function single(value: unknown): string | undefined {
  const first: unknown = Array.isArray(value) ? value[0] : value;
  return typeof first === 'string' || typeof first === 'number' || typeof first === 'boolean' ? String(first) : undefined;
}

function list(value: unknown): string[] {
  return Array.isArray(value) ? value : typeof value === 'string' ? [value] : [];
}

function oneOf<T extends string>(options: readonly T[], value: string | undefined): T | undefined {
  return options.find((option) => option === value);
}

function isoDate(value: string | undefined): string | undefined {
  return value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : undefined;
}
