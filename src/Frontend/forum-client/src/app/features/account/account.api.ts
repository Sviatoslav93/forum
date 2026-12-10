import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import { ReasonCategory } from '../reports/reports.api';

// Mirrors Forum.Moderation.Api's openapi.json (GetMyStanding, ListMySubmittedReports) and
// Forum.Discussions.Api's (CountMyPosts), reached through the BFF. Every call is about the signed-in
// user: the APIs take who that is from the token, never from the URL.

export type ReportStatus = 'Pending' | 'Valid' | 'Rejected';

export interface Assessment {
  violates: boolean;
  ruleId: string | null; // R1-R5; null when the post breaks no rule
  rationale: string;
  rulesVersion: string;
  assessedAt: string; // ISO 8601
}

// The verdict on a report about me: the rule, without the rationale. The model writes the rationale
// from a prompt that holds the reporter's reason, so it could repeat it.
export type VerdictAboutMe = Omit<Assessment, 'rationale'>;

export interface CitedPost {
  id: string;
  excerpt: string | null; // the first 280 characters; null if Moderation has no copy of the post
}

// A report about me: no reporter and no reason text, so it can't give the reporter away.
export interface ReportAboutMe {
  id: string;
  category: ReasonCategory;
  status: ReportStatus;
  submittedAt: string;
  post: CitedPost;
  assessment: VerdictAboutMe | null;
}

export interface MyStanding {
  blocked: boolean;
  blockedAt: string | null;
  validReporterCount: number;
  pendingCount: number;
  blockThreshold: number;
  thresholdReachedAt: string | null;
  reports: ReportAboutMe[]; // newest first
}

export interface SubmittedReport {
  id: string;
  reportedUser: { id: string; name: string | null };
  category: ReasonCategory;
  text: string;
  status: ReportStatus;
  submittedAt: string;
  post: CitedPost;
  assessment: Assessment | null;
}

@Injectable({ providedIn: 'root' })
export class AccountApi {
  private readonly http = inject(HttpClient);

  standing(): Observable<MyStanding> {
    return this.http.get<MyStanding>('/api/reports/me');
  }

  // Newest first.
  submittedReports(): Observable<SubmittedReport[]> {
    return this.http
      .get<{ items: SubmittedReport[] }>('/api/reports/submitted')
      .pipe(map((page) => page.items));
  }

  postCount(): Observable<number> {
    return this.http
      .get<{ count: number }>('/api/posts/mine/count')
      .pipe(map((answer) => answer.count));
  }
}
