import { Assessment, ReportAboutMe, SubmittedReport } from './account.api';
import { aboutMeItem, standingLevel, submittedItem, verdict } from './account.view';

const NOW = new Date('2026-12-10T11:00:00Z');

const violation: Assessment = {
  violates: true,
  ruleId: 'R3',
  rationale: 'Unsolicited promotion of a product with a link.',
  rulesVersion: 'v1',
  assessedAt: '2026-12-09T18:02:00Z',
};

const noViolation: Assessment = {
  violates: false,
  ruleId: null,
  rationale: 'A strong opinion; disagreement is allowed.',
  rulesVersion: 'v1',
  assessedAt: '2026-12-08T09:14:00Z',
};

function submitted(overrides: Partial<SubmittedReport> = {}): SubmittedReport {
  return {
    id: 'r1',
    reportedUser: { id: 'u1', name: 'spam@forum.test' },
    category: 'Spam',
    text: 'Advertising, posted in every thread.',
    status: 'Valid',
    submittedAt: '2026-12-10T10:58:00Z',
    post: { id: 'p1', excerpt: 'BUY CHEAP WATCHES' },
    assessment: null,
    ...overrides,
  };
}

function aboutMe(overrides: Partial<ReportAboutMe> = {}): ReportAboutMe {
  return {
    id: 'r2',
    category: 'HateSpeech',
    status: 'Valid',
    submittedAt: '2026-12-10T09:00:00Z',
    post: { id: 'p2', excerpt: 'My post' },
    assessment: null,
    ...overrides,
  };
}

describe('standingLevel', () => {
  const at = (validReporterCount: number, blocked = false) =>
    standingLevel({ validReporterCount, blockThreshold: 5, blocked, thresholdReachedAt: null });

  it('is good with no or few reports that count', () => {
    expect(at(0)).toBe('good');
    expect(at(2)).toBe('good');
  });

  it('is at risk from 60% of the threshold', () => {
    expect(at(3)).toBe('atRisk');
    expect(at(4)).toBe('atRisk');
  });

  it('is blocked when the account is blocked, whatever the count', () => {
    expect(at(0, true)).toBe('blocked');
    expect(at(5, true)).toBe('blocked');
  });

  it('with a threshold of 1, a single report puts the user at risk', () => {
    expect(
      standingLevel({
        validReporterCount: 1,
        blockThreshold: 1,
        blocked: false,
        thresholdReachedAt: null,
      }),
    ).toBe('atRisk');
  });

  it('is blocked once the threshold is reached, before the block itself arrives', () => {
    expect(
      standingLevel({
        validReporterCount: 5,
        blockThreshold: 5,
        blocked: false,
        thresholdReachedAt: '2026-12-10T10:00:00Z',
      }),
    ).toBe('blocked');
  });
});

describe('verdict', () => {
  it('names the broken rule', () => {
    const v = verdict(violation);

    expect(v.violates).toBe(true);
    expect(v.headline).toBe('Breaks R3 · No spam or advertising.');
    expect(v.rationale).toBe(violation.rationale);
    expect(v.meta).toContain('rules v1');
  });

  it('says when no rule is broken', () => {
    expect(verdict(noViolation).headline).toBe("Doesn't break a forum rule.");
  });

  it('names no title for a rule from another version of the rules', () => {
    expect(verdict({ ...violation, rulesVersion: 'v2' }).headline).toBe('Breaks forum rule R3.');
  });
});

describe('submittedItem', () => {
  it('shows whom I reported, my reason and the upheld status', () => {
    const item = submittedItem(submitted({ assessment: violation }), NOW);

    expect(item.title).toBe('You reported spam@forum.test');
    expect(item.reason).toBe('Advertising, posted in every thread.');
    expect(item.status).toEqual({ label: 'Upheld', severity: 'warn' });
    expect(item.postLabel).toBe('Their post');
    expect(item.time).toBe('2m');
    expect(item.verdict?.headline).toContain('R3');
  });

  it('falls back to "a user" when Moderation has no name', () => {
    const item = submittedItem(submitted({ reportedUser: { id: 'u1', name: null } }), NOW);

    expect(item.title).toBe('You reported a user');
  });

  it('is in review while pending, with no verdict yet', () => {
    const item = submittedItem(submitted({ status: 'Pending' }), NOW);

    expect(item.status.label).toBe('In review');
    expect(item.pending).toBe(true);
    expect(item.verdict).toBeNull();
  });

  it('a rejected report says it still uses up my one report', () => {
    const item = submittedItem(submitted({ status: 'Rejected', assessment: noViolation }), NOW);

    expect(item.status.label).toBe('Not upheld');
    expect(item.verdict?.meta).toContain('still uses up your one report');
  });
});

describe('aboutMeItem', () => {
  it('has no title and no reason, so the reporter stays hidden', () => {
    const item = aboutMeItem(aboutMe(), NOW);

    expect(item.title).toBeNull();
    expect(item.reason).toBeNull();
    expect(item.postLabel).toBe('Your post');
    expect(item.category).toBe('Hate speech');
  });

  it("shows the verdict's rule but has no rationale to show", () => {
    const { rationale: _, ...withoutRationale } = violation;

    const item = aboutMeItem(aboutMe({ assessment: withoutRationale }), NOW);

    expect(item.verdict?.headline).toBe('Breaks R3 · No spam or advertising.');
    expect(item.verdict?.rationale).toBeNull();
  });

  it('a valid report counts against me', () => {
    expect(aboutMeItem(aboutMe(), NOW).status).toEqual({
      label: 'Counts against you',
      severity: 'danger',
    });
  });
});
