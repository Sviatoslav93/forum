import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { PostSummary, PostsPage } from './posts.api';
import { LIST_ERROR, PUBLISH_ERROR, PostsStore } from './posts.store';

function post(id: string, authorName = 'bob@forum.test'): PostSummary {
  return {
    id,
    authorId: `author-${authorName}`,
    authorName,
    content: `post ${id}`,
    createdAt: '2026-12-09T10:00:00Z',
  };
}

describe('PostsStore', () => {
  let store: PostsStore;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), PostsStore],
    });
    store = TestBed.inject(PostsStore);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  const flushes = () => new Promise((resolve) => setTimeout(resolve));

  async function answerList(page: PostsPage, before?: string) {
    const request = backend.expectOne(
      (r) =>
        r.method === 'GET' && r.url === '/api/posts' && r.params.get('before') === (before ?? null),
    );
    expect(request.request.params.get('limit')).toBe('20');
    request.flush(page);
    await flushes();
  }

  async function loadFirst(page: PostsPage) {
    const loading = store.loadFirst();
    expect(store.status()).toBe('loading');
    await answerList(page);
    await loading;
  }

  it('loadFirst fills items and nextCursor', async () => {
    await loadFirst({ items: [post('3'), post('2')], nextCursor: '2' });

    expect(store.items().map((p) => p.id)).toEqual(['3', '2']);
    expect(store.nextCursor()).toBe('2');
    expect(store.status()).toBe('idle');
  });

  it('loadMore sends the cursor, appends, and drops posts it already has', async () => {
    await loadFirst({ items: [post('3'), post('2')], nextCursor: '2' });

    const more = store.loadMore();
    expect(store.status()).toBe('loadingMore');
    await answerList({ items: [post('2'), post('1')], nextCursor: null }, '2');
    await more;

    expect(store.items().map((p) => p.id)).toEqual(['3', '2', '1']);
    expect(store.nextCursor()).toBeNull();
  });

  it('loadMore does nothing on the last page', async () => {
    await loadFirst({ items: [post('1')], nextCursor: null });

    await store.loadMore();

    backend.expectNone('/api/posts');
  });

  it('a list error sets the message, and retry asks for the same page again', async () => {
    const loading = store.loadFirst();
    backend.expectOne((r) => r.url === '/api/posts').flush(null, { status: 503, statusText: 'x' });
    await loading;

    expect(store.status()).toBe('error');
    expect(store.error()).toBe(LIST_ERROR);

    const retry = store.retry();
    await answerList({ items: [post('1')], nextCursor: null });
    await retry;
    expect(store.error()).toBeNull();
    expect(store.items()).toHaveLength(1);
  });

  it('a failed "Load more" keeps the posts it has', async () => {
    await loadFirst({ items: [post('2')], nextCursor: '2' });

    const more = store.loadMore();
    backend.expectOne((r) => r.params.get('before') === '2').error(new ProgressEvent('offline'));
    await more;

    expect(store.items()).toHaveLength(1);
    expect(store.error()).toBe(LIST_ERROR);
  });

  it('publish posts the content, then fetches the first page again', async () => {
    await loadFirst({ items: [post('1')], nextCursor: null });

    const publishing = store.publish('Hello');
    expect(store.publishing()).toBe(true);
    const create = backend.expectOne({ method: 'POST', url: '/api/posts' });
    expect(create.request.body).toEqual({ content: 'Hello' });
    create.flush({ id: '2' }, { status: 201, statusText: 'Created' });

    expect(await publishing).toBe(true);
    expect(store.publishing()).toBe(false);
    await answerList({ items: [post('2', 'alice@forum.test'), post('1')], nextCursor: null });
    expect(store.items().map((p) => p.id)).toEqual(['2', '1']);
  });

  it("a 400 on publish shows the API's own message", async () => {
    const publishing = store.publish('x');
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush(
        { status: 400, detail: 'Post content must be 1-5000 characters.' },
        { status: 400, statusText: 'x' },
      );

    expect(await publishing).toBe(false);
    expect(store.publishError()).toBe('Post content must be 1-5000 characters.');
    expect(store.blocked()).toBe(false);
  });

  it('a 403 on publish marks the user as blocked', async () => {
    const publishing = store.publish('x');
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush(
        { status: 403, detail: 'Blocked users cannot create posts.' },
        { status: 403, statusText: 'x' },
      );

    expect(await publishing).toBe(false);
    expect(store.blocked()).toBe(true);
    expect(store.publishError()).toBeNull();
  });

  it('a server or network error on publish says it was not published', async () => {
    const publishing = store.publish('x');
    backend
      .expectOne({ method: 'POST', url: '/api/posts' })
      .flush(null, { status: 500, statusText: 'x' });

    expect(await publishing).toBe(false);
    expect(store.publishError()).toBe(PUBLISH_ERROR);
  });

  it('a "Load more" answer that arrives after a newer first page is dropped', async () => {
    await loadFirst({ items: [post('2')], nextCursor: '2' });

    const more = store.loadMore();
    const first = store.loadFirst();
    await answerList({ items: [post('3'), post('2')], nextCursor: '2' });
    await first;
    backend
      .expectOne((r) => r.params.get('before') === '2')
      .flush({ items: [post('1')], nextCursor: null });
    await more;

    expect(store.items().map((p) => p.id)).toEqual(['3', '2']);
    expect(store.nextCursor()).toBe('2');
  });

  it('after a failed refresh with older pages loaded, "Try again" fetches the first page', async () => {
    await loadFirst({ items: [post('2')], nextCursor: '2' });

    const refresh = store.loadFirst();
    backend.expectOne((r) => !r.params.has('before')).flush(null, { status: 503, statusText: 'x' });
    await refresh;

    const retry = store.retry();
    await answerList({ items: [post('3'), post('2')], nextCursor: '2' });
    await retry;
    expect(store.items().map((p) => p.id)).toEqual(['3', '2']);
  });
});
