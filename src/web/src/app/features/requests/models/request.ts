/** Mirrors the API's enums (sent and received as names). */
export const REQUEST_STATUSES = ['New', 'InProgress', 'Waiting', 'Completed'] as const;
export type RequestStatus = (typeof REQUEST_STATUSES)[number];

export const REQUEST_PRIORITIES = ['Low', 'Medium', 'High'] as const;
export type RequestPriority = (typeof REQUEST_PRIORITIES)[number];

const STATUS_LABELS: Record<RequestStatus, string> = {
  New: 'New',
  InProgress: 'In progress',
  Waiting: 'Waiting',
  Completed: 'Completed',
};

export function statusLabel(status: RequestStatus): string {
  return STATUS_LABELS[status];
}

export interface RequestDto {
  id: number;
  title: string;
  organizationName: string;
  status: RequestStatus;
  priority: RequestPriority;
  assignedTo: string | null;
  createdAt: string;
  updatedAt: string;
  version: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
