import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  effect,
  inject,
  signal,
} from '@angular/core';
import { MessageService } from 'primeng/api';
import { Button } from 'primeng/button';
import { Message } from 'primeng/message';
import { Skeleton } from 'primeng/skeleton';

import { AuthService } from '../../core/auth.service';
import { ReportDialog } from '../reports/report-dialog';
import { PostComposer } from './post-composer';
import { PostItem } from './post-item';
import { PostSummary } from './posts.api';
import { PostsStore } from './posts.store';

// The unsent text survives the feed going away: when the session expires, Home swaps the feed for
// the welcome card, and after signing in again the user gets the text back. Per tab, not kept.
export const DRAFT_STORAGE_KEY = 'forum-draft';

function readDraft(): string {
  try {
    return sessionStorage.getItem(DRAFT_STORAGE_KEY) ?? '';
  } catch {
    return '';
  }
}

function saveDraft(text: string): void {
  try {
    if (text) sessionStorage.setItem(DRAFT_STORAGE_KEY, text);
    else sessionStorage.removeItem(DRAFT_STORAGE_KEY);
  } catch {
    // No storage: the draft lives only as long as the page.
  }
}

// The signed-in home page: the composer on top, the newest posts below. The only component that
// talks to the store.
@Component({
  selector: 'app-feed',
  imports: [Button, Message, Skeleton, PostComposer, PostItem, ReportDialog],
  providers: [PostsStore],
  template: `
    @if (store.blocked()) {
      <p-message severity="error" role="alert" styleClass="block">
        <span>
          <strong>Your account is blocked, so you can't post.</strong><br />
          You can still read the forum.
        </span>
      </p-message>
    } @else {
      <app-post-composer
        class="block"
        [(text)]="draft"
        [publishing]="store.publishing()"
        [serverError]="store.publishError()"
        (submitted)="publish($event)"
      />
    }

    @if (store.status() === 'loading' && store.items().length === 0) {
      <ul class="post-list" aria-busy="true" aria-label="Loading posts">
        @for (width of skeletons; track $index) {
          <li class="skeleton">
            <p-skeleton shape="circle" size="2rem" />
            <div class="lines">
              <p-skeleton [width]="width[0]" height="0.625rem" />
              <p-skeleton [width]="width[1]" height="0.625rem" />
            </div>
          </li>
        }
      </ul>
    } @else if (store.items().length > 0) {
      <ul class="post-list" aria-label="Posts">
        @for (post of store.items(); track post.id) {
          <li>
            <app-post-item
              [post]="post"
              [canReport]="post.authorId !== auth.user()?.id"
              (report)="reporting.set(post)"
            />
          </li>
        }
        @if (store.nextCursor()) {
          @if (!store.error()) {
            <li class="more">
              <p-button
                label="Load more"
                text
                [loading]="store.status() === 'loadingMore'"
                (onClick)="loadMore()"
              />
            </li>
          }
        } @else {
          <li class="end">You've reached the first post.</li>
        }
      </ul>
    } @else if (!store.error() && store.status() === 'idle') {
      <div class="empty"><strong>No posts yet</strong>Write the first one.</div>
    }

    <app-report-dialog [post]="reporting()" (closed)="reporting.set(null)" />

    @if (store.error(); as error) {
      <p-message severity="warn" role="alert" styleClass="list-error">
        <div class="list-error-body">
          <span>{{ error }}</span>
          <p-button label="Try again" text size="small" (onClick)="store.retry()" />
        </div>
      </p-message>
    }
  `,
  styles: `
    :host {
      display: block;
    }
    .block,
    :host ::ng-deep .block {
      display: block;
      margin-bottom: 1rem;
    }
    .post-list {
      list-style: none;
      margin: 0;
      padding: 0;
      background: var(--p-content-background);
      border: 1px solid var(--p-content-border-color);
      border-radius: var(--p-content-border-radius);
      overflow: hidden;
    }
    .post-list > li + li {
      border-top: 1px solid var(--p-content-border-color);
    }
    .skeleton {
      display: flex;
      gap: 0.75rem;
      padding: 0.875rem 1rem;
    }
    .lines {
      flex: 1;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      padding-top: 0.25rem;
    }
    .more,
    .end {
      padding: 0.5rem;
      text-align: center;
    }
    .end {
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .empty {
      text-align: center;
      padding: 2rem 1rem;
      background: var(--p-content-background);
      border: 1px dashed var(--p-content-border-color);
      border-radius: var(--p-content-border-radius);
      color: var(--p-text-muted-color);
    }
    .empty strong {
      display: block;
      margin-bottom: 0.25rem;
      color: var(--p-text-color);
    }
    :host ::ng-deep .list-error {
      margin-top: 1rem;
    }
    .list-error-body {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      width: 100%;
    }
  `,
})
export class Feed {
  protected readonly store = inject(PostsStore);
  protected readonly auth = inject(AuthService);
  // The post whose author is being reported, while the report dialog is open.
  protected readonly reporting = signal<PostSummary | null>(null);
  private readonly messages = inject(MessageService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly draft = signal(readDraft());
  protected readonly skeletons = [
    ['35%', '90%'],
    ['28%', '70%'],
    ['40%', '80%'],
  ];

  constructor() {
    effect(() => saveDraft(this.draft()));
    void this.store.loadFirst();
  }

  protected async publish(content: string): Promise<void> {
    if (await this.store.publish(content)) {
      // The box stays editable while the post is sent: keep anything typed since.
      if (this.draft() === content) this.draft.set('');
      this.messages.add({ severity: 'success', summary: 'Post published', life: 3000 });
    }
  }

  // Keyboard and screen reader users land on the first post that was just loaded.
  protected async loadMore(): Promise<void> {
    const before = this.store.items().length;
    await this.store.loadMore();
    if (this.store.items().length > before) {
      afterNextRender(
        () => {
          const posts = this.host.nativeElement.querySelectorAll<HTMLElement>('article');
          posts[before]?.focus();
        },
        { injector: this.injector },
      );
    }
  }
}
