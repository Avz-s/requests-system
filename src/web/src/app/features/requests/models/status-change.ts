import { RequestDto, RequestStatus } from './request';

/**
 * Allowed transitions (Q02), mirrored from the API so the UI only offers valid moves.
 * The API still decides: a stale screen can offer a move that the server rejects (422).
 */
const TRANSITIONS: Record<RequestStatus, RequestStatus[]> = {
  New: ['InProgress'],
  InProgress: ['Waiting', 'Completed'],
  Waiting: ['InProgress'],
  Completed: [],
};

export function allowedTargets(status: RequestStatus): RequestStatus[] {
  return TRANSITIONS[status];
}

/** GET /api/requests/{id}/history, oldest first. */
export interface StatusHistoryEntry {
  id: number;
  previousStatus: RequestStatus;
  newStatus: RequestStatus;
  changedAt: string;
  changedBy: string;
}

export type StatusChangeOutcomeKind = 'Updated' | 'NotFound' | 'Conflict' | 'InvalidTransition';

/** One item of a bulk answer. `request` is the request as it is now (null for NotFound). */
export interface StatusChangeOutcome {
  requestId: number;
  kind: StatusChangeOutcomeKind;
  request: RequestDto | null;
  allowedTargets: RequestStatus[];
}

/** POST /api/requests/bulk-status (Q03: partial success, outcomes in the order sent). */
export interface BulkStatusResult {
  total: number;
  updated: number;
  notFound: number;
  conflicts: number;
  invalidTransitions: number;
  items: StatusChangeOutcome[];
}

export interface BulkStatusItem {
  id: number;
  expectedVersion: number;
}

export const MAX_BULK_ITEMS = 100;
