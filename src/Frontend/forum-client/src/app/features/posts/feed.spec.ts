import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MessageService } from 'primeng/api';

import { AuthService } from '../../core/auth.service';
import { Feed } from './feed';
import { PostSummary, PostsPage } from './posts.api';

function post(id: string): PostSummary {
  return {
    id,
    authorId: 'b',
    authorName: 'bob@forum.test',
    content: `post ${id}`,
    createdAt: '2026-12-09T10:00:00Z',
  };
}

describe('Feed', () => {
  let backend: HttpTestingController;
  let messages: { add: ReturnType<typeof vi.fn> };
  let fixture: ComponentFixture<Feed>;
  let page: HTMLElement;

  beforeEach(() => {
    sessionStorage.clear();
    messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: messages },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Feed);
    page = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => backend.verify());

  async function settle() {
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  }

  async function answerFirstPage(answer: PostsPage | { status: number }) {
    const request = backend.expectOne((r) => r.method === 'GET' && !r.params.has('before'));
    if ('status' in answer) request.flush(null, { status: answer.status, statusText: 'x' });
    else request.flush(answer);
    await settle();
  }

  it('shows skeletons while the first page loads, with the composer already usable', async () => {
    await fixture.whenStable();

    expect(page.querySelector('[aria-busy=true]')).not.toBeNull();
    expect(page.querySelector('textarea')).not.toBeNull();

    await answerFirstPage({ items: [], nextCursor: null });
  });

  it('lists posts, and hides "Load more" on the last page', async () => {
    await answerFirstPage({ items: [post('2'), post('1')], nextCursor: null });

    expect(page.querySelectorAll('app-post-item')).toHaveLength(2);
    expect(page.textContent).not.toContain('Load more');
    expect(page.textContent).toContain("You've reached the first post.");
  });

  it('loads the next page with "Load more"', async () => {
    await answerFirstPage({ items: [post('2')], nextCursor: '2' });

    const button = [...page.querySelectorAll('button')].find((b) =>
      b.textContent?.includes('Load more'),
    )!;
    button.click();
    backend
      .expectOne((r) => r.params.get('before') === '2')
      .flush({ items: [post('1')], nextCursor: null });
    await settle();

    expect(page.querySelectorAll('app-post-item')).toHaveLength(2);
  });

  it('shows the empty state when there are no posts', async () => {
    await answerFirstPage({ items: [], nextCursor: null });

    expect(page.textContent).toContain('No posts yet');
  });

  it('offers to try again when the list cannot be loaded', async () => {
    await answerFirstPage({ status: 503 });

    expect(page.textContent).toContain("We can't load posts right now.");
    expect(page.textContent).not.toContain('No posts yet');

    const retry = [...page.querySelectorAll('button')].find((b) =>
      b.textContent?.includes('Try again'),
    )!;
    retry.click();
    await answerFirstPage({ items: [post('1')], nextCursor: null });
    expect(page.querySelectorAll('app-post-item')).toHaveLength(1);
  });

  it('publishes, confirms with a toast, clears the composer and shows the new post on top', async () => {
    await answerFirstPage({ items: [post('1')], nextCursor: null });
    const textarea = page.querySelector('textarea')!;
    textarea.value = 'Hello';
    textarea.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush({ id: '2' }, { status: 201, statusText: 'Created' });
    await settle();
    await answerFirstPage({ items: [post('2'), post('1')], nextCursor: null });

    expect(messages.add).toHaveBeenCalledWith(
      expect.objectContaining({ summary: 'Post published' }),
    );
    expect(page.querySelector('textarea')!.value).toBe('');
    expect(page.querySelector('app-post-item')!.textContent).toContain('post 2');
  });

  it('replaces the composer with the blocked message after a 403, and keeps the list', async () => {
    await answerFirstPage({ items: [post('1')], nextCursor: null });
    const textarea = page.querySelector('textarea')!;
    textarea.value = 'Hello';
    textarea.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush(
        { status: 403, detail: 'Blocked users cannot create posts.' },
        { status: 403, statusText: 'x' },
      );
    await settle();

    expect(page.querySelector('textarea')).toBeNull();
    expect(page.textContent).toContain("Your account is blocked, so you can't post.");
    expect(page.querySelectorAll('app-post-item')).toHaveLength(1);
    expect(messages.add).not.toHaveBeenCalled();
  });

  async function type(value: string) {
    const textarea = page.querySelector('textarea')!;
    textarea.value = value;
    textarea.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('keeps text typed while the post was being sent', async () => {
    await answerFirstPage({ items: [], nextCursor: null });
    await type('Hello');

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await type('Hello, and more');
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush({ id: '2' }, { status: 201, statusText: 'Created' });
    await settle();
    await answerFirstPage({ items: [post('2')], nextCursor: null });

    expect(page.querySelector('textarea')!.value).toBe('Hello, and more');
  });

  it('keeps an unsent draft when the feed goes away (session expired) and restores it', async () => {
    await answerFirstPage({ items: [], nextCursor: null });
    await type('A long post');
    fixture.destroy();

    const again = TestBed.createComponent(Feed);
    await again.whenStable();
    backend.expectOne((r) => r.method === 'GET').flush({ items: [], nextCursor: null });

    expect((again.nativeElement as HTMLElement).querySelector('textarea')!.value).toBe(
      'A long post',
    );
  });

  it('forgets the draft once it is published', async () => {
    await answerFirstPage({ items: [], nextCursor: null });
    await type('Hello');
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush({ id: '2' }, { status: 201, statusText: 'Created' });
    await settle();
    await answerFirstPage({ items: [post('2')], nextCursor: null });

    expect(sessionStorage.length).toBe(0);
  });
});

describe('Feed reporting', () => {
  it('offers "More actions" on other people\'s posts only', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: { add: vi.fn() } },
        {
          provide: AuthService,
          useValue: { user: signal({ id: 'me', email: 'me@forum.test', expiresAt: '' }) },
        },
      ],
    });
    const backend = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(Feed);
    await fixture.whenStable();

    backend
      .expectOne((r) => r.method === 'GET')
      .flush({ items: [{ ...post('2'), authorId: 'me' }, post('1')], nextCursor: null });
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();

    const items = (fixture.nativeElement as HTMLElement).querySelectorAll('app-post-item');
    expect(items[0].querySelector('[aria-label="More actions"]')).toBeNull();
    expect(items[1].querySelector('[aria-label="More actions"]')).not.toBeNull();
    backend.verify();
  });
});
