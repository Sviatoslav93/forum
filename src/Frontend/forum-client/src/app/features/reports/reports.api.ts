import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { httpStatus, problemMessage } from '../../core/problem';

// Mirrors Forum.Moderation.Api's openapi.json (SubmitReport), reached through the BFF.
export type ReasonCategory = 'Spam' | 'Harassment' | 'HateSpeech' | 'Other';

export const REASON_CATEGORIES: readonly { value: ReasonCategory; label: string }[] = [
  { value: 'Spam', label: 'Spam or advertising' },
  { value: 'Harassment', label: 'Harassment' },
  { value: 'HateSpeech', label: 'Hate speech' },
  { value: 'Other', label: 'Something else' },
];

// Same rule as Moderation's Reason: 1-500 characters, not only whitespace.
export const MAX_REASON_LENGTH = 500;

export interface SubmitReportRequest {
  postId: string;
  category: ReasonCategory;
  text: string;
}

export interface SubmitReportResponse {
  id: string;
}

export function reasonTextError(text: string): string | null {
  if (text.trim().length === 0) return 'Say what is wrong with this post.';
  if (text.length > MAX_REASON_LENGTH) {
    return `A reason can be up to ${MAX_REASON_LENGTH} characters. Shorten yours by ${text.length - MAX_REASON_LENGTH}.`;
  }
  return null;
}

// What to tell the reporter when Moderation refuses a report.
export function reportErrorMessage(error: unknown): string {
  switch (httpStatus(error)) {
    case 409:
      return 'You have already reported this user. Each user can be reported once by each person.';
    case 403:
      return "Your account is blocked, so you can't report.";
    case 404:
      return "This post isn't available for reporting yet. Try again in a moment.";
    case 400:
      return problemMessage(error, 'Check the reason and try again.');
    default:
      return "The report couldn't be sent. Try again.";
  }
}

@Injectable({ providedIn: 'root' })
export class ReportsApi {
  private readonly http = inject(HttpClient);

  submit(request: SubmitReportRequest): Observable<SubmitReportResponse> {
    return this.http.post<SubmitReportResponse>('/api/reports', request);
  }
}
