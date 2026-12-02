import { HttpErrorResponse } from '@angular/common/http';

/** The API's error body (RFC 9457 ProblemDetails, plus `code` and per-field `errors`). */
export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

export function problemOf(error: unknown): ProblemDetails | undefined {
  return error instanceof HttpErrorResponse && error.error && typeof error.error === 'object'
    ? (error.error as ProblemDetails)
    : undefined;
}

/** One sentence for the user. Never shows stack traces or raw bodies. */
export function describeError(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Something went wrong.';
  }

  if (error.status === 0) {
    return 'The server could not be reached. Check your connection and try again.';
  }

  if (error.status >= 500) {
    return 'The server had a problem. Try again in a moment.';
  }

  const problem = problemOf(error);
  const fieldErrors = problem?.errors ? Object.values(problem.errors).flat() : [];
  if (fieldErrors.length > 0) {
    return fieldErrors.join(' ');
  }

  return problem?.title ?? `The server answered with an error (${error.status}).`;
}
