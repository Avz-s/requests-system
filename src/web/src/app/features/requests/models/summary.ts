import { RequestPriority, RequestStatus } from './request';

/** GET /api/requests/aggregations. "Open" means not Completed (Q15). */
export interface RequestSummary {
  total: number;
  byStatus: { status: RequestStatus; count: number }[];
  openByPriority: { priority: RequestPriority; count: number }[];
  topAssigneesByOpen: { assignedTo: string; openCount: number }[];
}
