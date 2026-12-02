import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult, RequestDto } from '../models/request';
import { RequestFilters, RequestQuery, toParams } from '../models/request-query';
import { RequestSummary } from '../models/summary';

/** HTTP only: maps calls to the API. No state, no error handling (the store decides). */
@Injectable({ providedIn: 'root' })
export class RequestsApiService {
  private readonly http = inject(HttpClient);

  list(query: RequestQuery): Observable<PagedResult<RequestDto>> {
    return this.http.get<PagedResult<RequestDto>>('/api/requests', { params: toParams(query) });
  }

  summary(filters: RequestFilters): Observable<RequestSummary> {
    return this.http.get<RequestSummary>('/api/requests/aggregations', { params: toParams(filters) });
  }

  assignees(): Observable<string[]> {
    return this.http.get<string[]>('/api/lookups/assignees');
  }

  organizations(): Observable<string[]> {
    return this.http.get<string[]>('/api/lookups/organizations');
  }
}
