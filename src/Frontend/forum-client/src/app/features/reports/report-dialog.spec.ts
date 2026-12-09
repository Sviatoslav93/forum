import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MessageService } from 'primeng/api';

import { PostSummary } from '../posts/posts.api';
import { ReportDialog } from './report-dialog';
import { reasonTextError, reportErrorMessage } from './reports.api';
import { HttpErrorResponse } from '@angular/common/http';

const franksPost: PostSummary = {
  id: 'p1',
  authorId: 'frank',
  authorName: 'frank@forum.test',
  content: 'Buy cheap pills',
  createdAt: '2026-12-09T10:00:00Z',
};

describe('reasonTextError', () => {
  it.each([
    ['', 'Say what is wrong with this post.'],
    ['   ', 'Say what is wrong with this post.'],
    ['x', null],
    ['x'.repeat(500), null],
  ])('%j gives %j', (text, expected) => {
    expect(reasonTextError(text)).toBe(expected);
  });

  it('refuses more than 500 characters', () => {
    expect(reasonTextError('x'.repeat(501))).toContain('Shorten yours by 1');
  });
});

describe('reportErrorMessage', () => {
  it.each([
    [409, 'already reported'],
    [403, 'blocked'],
    [404, "isn't available"],
    [500, "couldn't be sent"],
  ])('explains a %i', (status, text) => {
    expect(reportErrorMessage(new HttpErrorResponse({ status }))).toContain(text);
  });
});

describe('ReportDialog', () => {
  let backend: HttpTestingController;
  let messages: { add: ReturnType<typeof vi.fn> };
  let fixture: ComponentFixture<ReportDialog>;
  let closedCount: number;

  beforeEach(async () => {
    messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: messages },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ReportDialog);
    closedCount = 0;
    fixture.componentInstance.closed.subscribe(() => closedCount++);
    fixture.componentRef.setInput('post', franksPost);
    await fixture.whenStable();
  });

  afterEach(() => backend.verify());

  // The dialog renders into the body (an overlay), not into the fixture.
  const dialog = () => document.body.querySelector('.p-dialog') as HTMLElement;

  async function type(text: string) {
    const textarea = dialog().querySelector('textarea')!;
    textarea.value = text;
    textarea.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function submit() {
    dialog().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('shows the post being cited as evidence', () => {
    expect(dialog().textContent).toContain('Report frank@forum.test');
    expect(dialog().querySelector('.evidence')!.textContent).toBe('Buy cheap pills');
  });

  it('does not send a report without a reason', async () => {
    await submit();

    backend.expectNone('/api/reports');
    expect(dialog().textContent).toContain('Say what is wrong with this post.');
  });

  it('sends the post, category and reason, then thanks the reporter and closes', async () => {
    await type('Advertising in every thread');
    await submit();

    const request = backend.expectOne('/api/reports');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      postId: 'p1',
      category: 'Spam',
      text: 'Advertising in every thread',
    });
    request.flush({ id: 'r1' }, { status: 201, statusText: 'Created' });
    await fixture.whenStable();

    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Report sent' }));
    expect(closedCount).toBe(1);
  });

  it('stays open and explains a duplicate report', async () => {
    await type('Again');
    await submit();

    backend
      .expectOne('/api/reports')
      .flush(
        { status: 409, detail: 'You have already reported this user.' },
        { status: 409, statusText: 'Conflict' },
      );
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();

    expect(dialog().textContent).toContain('You have already reported this user.');
    expect(closedCount).toBe(0);
    expect(messages.add).not.toHaveBeenCalled();
  });
});
