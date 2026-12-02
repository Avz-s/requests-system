import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DEFAULT_QUERY } from '../models/request-query';
import { RequestsApiService } from './requests-api.service';

describe('RequestsApiService', () => {
  let api: RequestsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(RequestsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends only non-default parameters, with repeated keys for lists', () => {
    api.list({ ...DEFAULT_QUERY, status: ['New', 'Waiting'], search: 'מחשב', page: 3 }).subscribe();

    const request = http.expectOne((r) => r.url === '/api/requests');
    expect(request.request.params.getAll('status')).toEqual(['New', 'Waiting']);
    expect(request.request.params.get('search')).toBe('מחשב');
    expect(request.request.params.get('page')).toBe('3');
    expect(request.request.params.has('pageSize')).toBe(false);
    expect(request.request.params.has('sortBy')).toBe(false);
    request.flush({ items: [], page: 3, pageSize: 25, totalCount: 0, totalPages: 0 });
  });

  it('sends the summary without parameters when nothing is filtered (the cached case)', () => {
    api.summary(DEFAULT_QUERY).subscribe();

    const request = http.expectOne('/api/requests/aggregations');
    expect(request.request.params.keys()).toEqual([]);
    request.flush({ total: 0, byStatus: [], openByPriority: [], topAssigneesByOpen: [] });
  });
});
