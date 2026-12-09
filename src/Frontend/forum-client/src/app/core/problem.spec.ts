import { HttpErrorResponse } from '@angular/common/http';

import { problemMessage } from './problem';

describe('problemMessage', () => {
  const answer = (error: unknown) => new HttpErrorResponse({ status: 400, error });

  it("uses the problem's detail", () => {
    expect(problemMessage(answer({ title: 'Bad', detail: 'Too long.' }), 'x')).toBe('Too long.');
  });

  it('falls back to the title without a detail', () => {
    expect(problemMessage(answer({ title: 'Bad request' }), 'x')).toBe('Bad request');
  });

  it('falls back to the given text for a body that is not a problem', () => {
    expect(problemMessage(answer('<html>'), 'Try again.')).toBe('Try again.');
    expect(problemMessage(new Error('network'), 'Try again.')).toBe('Try again.');
  });
});
