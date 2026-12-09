import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { httpStatus, problemMessage } from '../../core/problem';
import { PostSummary, PostsApi } from './posts.api';

export type FeedStatus = 'idle' | 'loading' | 'loadingMore' | 'error';

export const LIST_ERROR = "We can't load posts right now.";
export const PUBLISH_ERROR = "Your post wasn't published. Try again.";

// The feed's state. Provided by the Feed component, not root, so the list is fresh each time the
// page opens. A 401 on any call is handled once, by unauthorizedInterceptor.
@Injectable()
export class PostsStore {
  private readonly api = inject(PostsApi);

  private readonly _items = signal<PostSummary[]>([]);
  private readonly _nextCursor = signal<string | null>(null);
  private readonly _status = signal<FeedStatus>('idle');
  private readonly _error = signal<string | null>(null);
  private readonly _publishing = signal(false);
  private readonly _publishError = signal<string | null>(null);
  private readonly _blocked = signal(false);
  // Bumped by loadFirst(): an answer to an older request (e.g. a 'Load more' still in flight when a
  // publish fetches the first page again) is dropped instead of mixing two versions of the list.
  private generation = 0;
  // Which request the list error came from, so "Try again" repeats that one.
  private failedRequest: 'first' | 'more' = 'first';

  // Posts loaded so far, newest first.
  readonly items = this._items.asReadonly();
  // null on the last page: no "Load more".
  readonly nextCursor = this._nextCursor.asReadonly();
  readonly status = this._status.asReadonly();
  // The list's error message, or null.
  readonly error = this._error.asReadonly();
  // A POST is in flight.
  readonly publishing = this._publishing.asReadonly();
  // Why the last publish failed (the API's own message for a 400), or null.
  readonly publishError = this._publishError.asReadonly();
  // The API answered 403 to a create: this user may not post. Reading still works.
  readonly blocked = this._blocked.asReadonly();

  // Fetches the newest page and replaces the list. The feed keeps showing the posts it has while
  // this runs (after a publish), and shows skeletons only when it has none.
  async loadFirst(): Promise<void> {
    const generation = ++this.generation;
    this._status.set('loading');
    this._error.set(null);
    try {
      const page = await firstValueFrom(this.api.list());
      if (generation !== this.generation) return;
      this._items.set(page.items);
      this._nextCursor.set(page.nextCursor);
      this._status.set('idle');
    } catch {
      if (generation === this.generation) this.failed('first');
    }
  }

  async loadMore(): Promise<void> {
    const cursor = this._nextCursor();
    if (!cursor || this.busy()) return;

    const generation = this.generation;
    this._status.set('loadingMore');
    this._error.set(null);
    try {
      const page = await firstValueFrom(this.api.list(cursor));
      if (generation !== this.generation) return;
      // A post can only shift between pages when the first page is fetched again: drop repeats.
      const known = new Set(this._items().map((p) => p.id));
      this._items.update((items) => [...items, ...page.items.filter((p) => !known.has(p.id))]);
      this._nextCursor.set(page.nextCursor);
      this._status.set('idle');
    } catch {
      if (generation === this.generation) this.failed('more');
    }
  }

  // "Try again" after a list error: the page that failed.
  retry(): Promise<void> {
    return this.failedRequest === 'more' ? this.loadMore() : this.loadFirst();
  }

  // Returns whether the post was published. On success the first page is fetched again: the API
  // returns only the new post's ID, and the author name it stores comes from the token, which the
  // browser never sees.
  async publish(content: string): Promise<boolean> {
    if (this._publishing()) return false;

    this._publishing.set(true);
    this._publishError.set(null);
    try {
      await firstValueFrom(this.api.create(content));
    } catch (error) {
      const status = httpStatus(error);
      if (status === 403) {
        this._blocked.set(true);
      } else if (status === 400) {
        this._publishError.set(problemMessage(error, PUBLISH_ERROR));
      } else if (status !== 401) {
        this._publishError.set(PUBLISH_ERROR);
      }
      return false;
    } finally {
      this._publishing.set(false);
    }

    void this.loadFirst();
    return true;
  }

  private busy(): boolean {
    const status = this._status();
    return status === 'loading' || status === 'loadingMore';
  }

  private failed(request: 'first' | 'more'): void {
    this.failedRequest = request;
    this._status.set('error');
    this._error.set(LIST_ERROR);
  }
}
