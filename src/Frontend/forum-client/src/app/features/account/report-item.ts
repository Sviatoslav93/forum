import { Component, input } from '@angular/core';
import { Tag } from 'primeng/tag';

import { ReportItemView } from './account.view';

// One report on the account page, in either tab. Everything is bound as text, never as HTML: the
// excerpt, the reason and the verdict's rationale all come from users or a language model.
@Component({
  selector: 'app-report-item',
  imports: [Tag],
  template: `
    @let item = report();
    <article class="report">
      <div class="head">
        <p-tag [value]="item.status.label" [severity]="item.status.severity" />
        @if (item.title) {
          <span class="title">{{ item.title }}</span>
        }
        <p-tag [value]="item.category" severity="secondary" />
        <time [title]="item.fullTime">{{ item.time }}</time>
      </div>

      <div class="label">{{ item.postLabel }}</div>
      @if (item.excerpt !== null) {
        <blockquote class="evidence">{{ item.excerpt }}</blockquote>
      } @else {
        <p class="missing">The post is no longer available.</p>
      }

      @if (item.reason !== null) {
        <div class="label">Your reason</div>
        <p class="reason">{{ item.reason }}</p>
      }

      @if (item.verdict; as verdict) {
        <div class="verdict" [class.violates]="verdict.violates">
          <strong>{{ verdict.headline }}</strong> {{ verdict.rationale }}
          <span class="meta">{{ verdict.meta }}</span>
        </div>
      } @else if (item.pending) {
        <p class="waiting">
          <i class="pi pi-spin pi-spinner" aria-hidden="true"></i>
          Checking the post against the forum rules. This usually takes a few seconds.
        </p>
      }
    </article>
  `,
  styles: `
    .report {
      padding: 0.875rem 1rem;
    }
    .head {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem;
    }
    .title {
      font-weight: 600;
      color: var(--p-text-color);
      overflow-wrap: anywhere;
    }
    time {
      margin-left: auto;
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .label {
      margin: 0.625rem 0 0.125rem;
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .evidence {
      margin: 0;
      padding: 0.5rem 0.625rem;
      border-left: 3px solid var(--p-content-border-color);
      background: var(--p-content-hover-background);
      border-radius: 0 var(--p-content-border-radius) var(--p-content-border-radius) 0;
      white-space: pre-wrap;
      overflow-wrap: anywhere;
      display: -webkit-box;
      -webkit-line-clamp: 2;
      -webkit-box-orient: vertical;
      overflow: hidden;
    }
    .missing,
    .waiting {
      margin: 0.625rem 0 0;
      font-size: 0.875rem;
      color: var(--p-text-muted-color);
    }
    .missing {
      margin-top: 0;
      font-style: italic;
    }
    .reason {
      margin: 0;
      overflow-wrap: anywhere;
    }
    .verdict {
      margin-top: 0.625rem;
      padding: 0.5rem 0.625rem;
      border: 1px solid var(--p-content-border-color);
      border-radius: var(--p-content-border-radius);
      background: var(--p-content-hover-background);
      font-size: 0.875rem;
    }
    /* Aura's yellow, see-through so it suits light and dark alike. */
    .verdict.violates {
      border-color: color-mix(in srgb, var(--p-yellow-500) 40%, transparent);
      background: color-mix(in srgb, var(--p-yellow-500) 10%, transparent);
    }
    .meta {
      display: block;
      margin-top: 0.125rem;
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
  `,
})
export class ReportItem {
  readonly report = input.required<ReportItemView>();
}
