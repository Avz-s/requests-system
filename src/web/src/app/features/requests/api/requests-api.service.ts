import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult, RequestDto, RequestStatus } from '../models/request';
import { BulkStatusItem, BulkStatusResult, StatusHistoryEntry } from '../models/status-change';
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

  get(id: number): Observable<RequestDto> {
    return this.http.get<RequestDto>(`/api/requests/${id}`);
  }

  history(id: number): Observable<StatusHistoryEntry[]> {
    return this.http.get<StatusHistoryEntry[]>(`/api/requests/${id}/history`);
  }

  /** 200 with the updated request; 409 / 422 / 404 come back as errors with ProblemDetails. */
  changeStatus(id: number, newStatus: RequestStatus, expectedVersion: number): Observable<RequestDto> {
    return this.http.patch<RequestDto>(`/api/requests/${id}/status`, { newStatus, expectedVersion });
  }

  bulkStatus(newStatus: RequestStatus, items: BulkStatusItem[]): Observable<BulkStatusResult> {
    return this.http.post<BulkStatusResult>('/api/requests/bulk-status', { newStatus, items });
  }
}
