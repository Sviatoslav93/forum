import { HttpErrorResponse } from '@angular/common/http';

// The APIs answer errors with ProblemDetails (RFC 9457). Show the API's own words when it sent
// some, otherwise the fallback (network errors, empty bodies, HTML from a proxy).
export function problemMessage(error: unknown, fallback: string): string {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const { detail, title } = error.error as { detail?: unknown; title?: unknown };
    if (typeof detail === 'string' && detail.length > 0) return detail;
    if (typeof title === 'string' && title.length > 0) return title;
  }
  return fallback;
}

export function httpStatus(error: unknown): number | undefined {
  return error instanceof HttpErrorResponse ? error.status : undefined;
}
