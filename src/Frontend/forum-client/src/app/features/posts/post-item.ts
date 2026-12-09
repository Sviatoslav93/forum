import { Component, computed, input } from '@angular/core';
import { Avatar } from 'primeng/avatar';

import { PostSummary } from './posts.api';

const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;

// "now", "2m", "3h", then the date ("9 Dec", or "9 Dec 2025" for an earlier year).
export function relativeTime(iso: string, now = new Date()): string {
  const date = new Date(iso);
  const elapsed = now.getTime() - date.getTime();
  if (elapsed < MINUTE) return 'now';
  if (elapsed < HOUR) return `${Math.floor(elapsed / MINUTE)}m`;
  if (elapsed < DAY) return `${Math.floor(elapsed / HOUR)}h`;
  return date.toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: date.getFullYear() === now.getFullYear() ? undefined : 'numeric',
  });
}

// "9 Dec 2026, 10:58", for the time's tooltip.
export function fullTime(iso: string): string {
  return new Date(iso).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' });
}

// The same author always gets the same tint. styles.css defines each tone for light and dark.
export const AVATAR_TONES = ['a', 'b', 'c'] as const;

export function avatarTone(authorId: string): (typeof AVATAR_TONES)[number] {
  let hash = 0;
  for (const char of authorId) hash = (hash * 31 + char.charCodeAt(0)) | 0;
  return AVATAR_TONES[Math.abs(hash) % AVATAR_TONES.length];
}

// One post. The content is bound as text, never as HTML.
@Component({
  selector: 'app-post-item',
  imports: [Avatar],
  template: `
    <article class="post" tabindex="-1">
      <p-avatar
        [label]="initials()"
        shape="circle"
        [style.background-color]="'var(--avatar-' + tone() + '-bg)'"
        [style.color]="'var(--avatar-' + tone() + '-fg)'"
        aria-hidden="true"
      />
      <div class="body">
        <div class="meta">
          <span class="author">{{ post().authorName }}</span>
          <time [attr.datetime]="post().createdAt" [title]="title()">{{ time() }}</time>
        </div>
        <p class="content">{{ post().content }}</p>
      </div>
    </article>
  `,
  styles: `
    .post {
      display: flex;
      gap: 0.75rem;
      padding: 0.875rem 1rem;
      outline: none;
    }
    .post:focus-visible {
      box-shadow: inset 0 0 0 2px var(--p-primary-color);
    }
    p-avatar {
      flex: none;
      font-size: 0.75rem;
      font-weight: 600;
      text-transform: uppercase;
    }
    .body {
      flex: 1;
      min-width: 0;
    }
    .meta {
      display: flex;
      gap: 0.5rem;
      align-items: baseline;
    }
    .author {
      font-weight: 600;
      color: var(--p-text-color);
      overflow-wrap: anywhere;
    }
    time {
      flex: none;
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .content {
      margin: 0.125rem 0 0;
      white-space: pre-wrap;
      overflow-wrap: anywhere;
      color: var(--p-text-color);
    }
  `,
})
export class PostItem {
  readonly post = input.required<PostSummary>();

  protected readonly initials = computed(() => this.post().authorName.slice(0, 2));
  protected readonly tone = computed(() => avatarTone(this.post().authorId));
  protected readonly time = computed(() => relativeTime(this.post().createdAt));
  protected readonly title = computed(() => fullTime(this.post().createdAt));
}
