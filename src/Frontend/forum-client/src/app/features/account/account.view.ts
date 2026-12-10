import { TagSeverity } from 'primeng/types/tag';

import { fullTime, relativeTime } from '../posts/post-item';
import { ReasonCategory } from '../reports/reports.api';
import {
  Assessment,
  MyStanding,
  ReportAboutMe,
  ReportStatus,
  SubmittedReport,
  VerdictAboutMe,
} from './account.api';

// Pure mapping from the API's answers to what the account page shows. No Angular here, so it is
// tested on its own (account.view.spec.ts).

export type StandingLevel = 'good' | 'atRisk' | 'blocked';

// A user is at risk once 60% of the threshold counts (3 of 5): early enough to change course.
export const AT_RISK_SHARE = 0.6;

// Reaching the threshold blocks the account a moment later (Identity locks it, then Moderation hears
// of it): from the threshold on, the user is shown as blocked.
export function standingLevel(
  standing: Pick<
    MyStanding,
    'blocked' | 'validReporterCount' | 'blockThreshold' | 'thresholdReachedAt'
  >,
): StandingLevel {
  if (standing.blocked || standing.thresholdReachedAt !== null) return 'blocked';
  const atRisk =
    standing.validReporterCount > 0 &&
    standing.validReporterCount >= standing.blockThreshold * AT_RISK_SHARE;
  return atRisk ? 'atRisk' : 'good';
}

export const STANDING_TAGS: Record<StandingLevel, { label: string; severity: TagSeverity }> = {
  good: { label: 'Good standing', severity: 'success' },
  atRisk: { label: 'At risk', severity: 'warn' },
  blocked: { label: 'Blocked', severity: 'danger' },
};

export const CATEGORY_LABELS: Record<ReasonCategory, string> = {
  Spam: 'Spam',
  Harassment: 'Harassment',
  HateSpeech: 'Hate speech',
  Other: 'Other',
};

// The forum rules (docs/forum-rules.md), to name the rule a verdict cites. Titles are known for this
// version only; a verdict made against another one shows its rule ID without a title.
export const FORUM_RULES_VERSION = 'v1';

export const FORUM_RULES: Record<string, string> = {
  R1: 'No harassment or personal attacks',
  R2: 'No hate speech',
  R3: 'No spam or advertising',
  R4: 'No sharing of personal data',
  R5: 'No explicit sexual or violent content',
};

export interface StatusTag {
  label: string;
  severity: TagSeverity;
}

// The same status reads differently to the reporter and to the reported user.
const SUBMITTED_STATUS: Record<ReportStatus, StatusTag> = {
  Pending: { label: 'In review', severity: 'info' },
  Valid: { label: 'Upheld', severity: 'warn' },
  Rejected: { label: 'Not upheld', severity: 'secondary' },
};

const ABOUT_ME_STATUS: Record<ReportStatus, StatusTag> = {
  Pending: { label: 'In review', severity: 'info' },
  Valid: { label: 'Counts against you', severity: 'danger' },
  Rejected: { label: 'Not upheld', severity: 'secondary' },
};

export interface Verdict {
  violates: boolean;
  headline: string; // "Breaks R3 · No spam or advertising." or "Doesn't break a forum rule."
  rationale: string | null; // null on reports about me: the API leaves it out
  meta: string; // "Assessed 9 Dec 2026, 18:02 · rules v1"
}

export function verdict(assessment: Assessment | VerdictAboutMe, note?: string): Verdict {
  const rule = assessment.ruleId;
  const title =
    rule && assessment.rulesVersion === FORUM_RULES_VERSION ? FORUM_RULES[rule] : undefined;
  const headline =
    assessment.violates && rule
      ? title
        ? `Breaks ${rule} · ${title}.`
        : `Breaks forum rule ${rule}.`
      : "Doesn't break a forum rule.";
  const meta = [`Assessed ${fullTime(assessment.assessedAt)}`, `rules ${assessment.rulesVersion}`];
  if (note) meta.push(note);
  return {
    violates: assessment.violates,
    headline,
    rationale: 'rationale' in assessment ? assessment.rationale : null,
    meta: meta.join(' · '),
  };
}

// One row of either tab, ready to render.
export interface ReportItemView {
  id: string;
  status: StatusTag;
  category: string;
  title: string | null; // "You reported bob@forum.test"; null for reports about me
  time: string;
  fullTime: string;
  postLabel: string;
  excerpt: string | null;
  reason: string | null; // the reporter's own words; only on reports I submitted
  pending: boolean;
  verdict: Verdict | null;
}

export function submittedItem(report: SubmittedReport, now = new Date()): ReportItemView {
  // A rejected report still counts as the reporter's one report about that user (forum rules).
  const note =
    report.status === 'Rejected'
      ? 'This report still uses up your one report about this user.'
      : undefined;
  return {
    id: report.id,
    status: SUBMITTED_STATUS[report.status],
    category: CATEGORY_LABELS[report.category] ?? report.category,
    title: `You reported ${report.reportedUser.name ?? 'a user'}`,
    time: relativeTime(report.submittedAt, now),
    fullTime: fullTime(report.submittedAt),
    postLabel: 'Their post',
    excerpt: report.post.excerpt,
    reason: report.text,
    pending: report.status === 'Pending',
    verdict: report.assessment ? verdict(report.assessment, note) : null,
  };
}

export function aboutMeItem(report: ReportAboutMe, now = new Date()): ReportItemView {
  return {
    id: report.id,
    status: ABOUT_ME_STATUS[report.status],
    category: CATEGORY_LABELS[report.category] ?? report.category,
    title: null,
    time: relativeTime(report.submittedAt, now),
    fullTime: fullTime(report.submittedAt),
    postLabel: 'Your post',
    excerpt: report.post.excerpt,
    reason: null,
    pending: report.status === 'Pending',
    verdict: report.assessment ? verdict(report.assessment) : null,
  };
}

// "9 Dec 2026"
export function shortDate(iso: string): string {
  return new Date(iso).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  });
}
