import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { Button } from 'primeng/button';
import { Dialog } from 'primeng/dialog';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { Textarea } from 'primeng/textarea';
import { firstValueFrom } from 'rxjs';

import { PostSummary } from '../posts/posts.api';
import {
  MAX_REASON_LENGTH,
  REASON_CATEGORIES,
  ReasonCategory,
  ReportsApi,
  reasonTextError,
  reportErrorMessage,
} from './reports.api';

// Reports the author of a post. Open while `post` is set; emits `closed` when it should close.
// Reports are about users: the post is the evidence, and its author is who gets reported.
@Component({
  selector: 'app-report-dialog',
  imports: [FormsModule, Button, Dialog, Message, Select, Textarea],
  template: `
    <p-dialog
      [header]="'Report ' + (post()?.authorName ?? '')"
      [visible]="!!post()"
      (visibleChange)="$event || close()"
      [modal]="true"
      [draggable]="false"
      [style]="{ width: '32rem', maxWidth: '95vw' }"
    >
      @if (post(); as cited) {
        <form (ngSubmit)="submit(cited)">
          <p class="hint">
            You can report a user once. Enough reports from different people block the account.
          </p>
          <blockquote class="evidence">{{ cited.content }}</blockquote>

          <label for="report-category">What's wrong?</label>
          <p-select
            inputId="report-category"
            name="category"
            [options]="categories"
            optionLabel="label"
            optionValue="value"
            [ngModel]="category()"
            (ngModelChange)="category.set($event)"
            styleClass="field"
          />

          <label for="report-text">Reason</label>
          <textarea
            pTextarea
            id="report-text"
            name="text"
            rows="3"
            aria-describedby="report-counter"
            [ngModel]="text()"
            (ngModelChange)="edit($event)"
            [invalid]="!!error()"
          ></textarea>
          <span id="report-counter" class="counter" [class.over]="text().length > max">
            {{ text().length }} / {{ max }}
          </span>

          @if (error(); as message) {
            <p-message severity="error" role="alert" styleClass="error">{{ message }}</p-message>
          }

          <div class="actions">
            <p-button label="Cancel" text type="button" (onClick)="close()" />
            <p-button label="Report" severity="danger" type="submit" [loading]="sending()" />
          </div>
        </form>
      }
    </p-dialog>
  `,
  styles: `
    form {
      display: flex;
      flex-direction: column;
      gap: 0.375rem;
    }
    .hint {
      margin: 0 0 0.5rem;
      font-size: 0.875rem;
      color: var(--p-text-muted-color);
    }
    .evidence {
      margin: 0 0 0.75rem;
      padding: 0.5rem 0.75rem;
      border-left: 3px solid var(--p-content-border-color);
      white-space: pre-wrap;
      overflow-wrap: anywhere;
      max-height: 8rem;
      overflow: auto;
    }
    label {
      font-weight: 600;
      font-size: 0.875rem;
    }
    :host ::ng-deep .field {
      width: 100%;
      margin-bottom: 0.5rem;
    }
    textarea {
      width: 100%;
      resize: vertical;
    }
    .counter {
      align-self: flex-end;
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .counter.over {
      color: var(--p-red-500);
      font-weight: 600;
    }
    .actions {
      display: flex;
      justify-content: flex-end;
      gap: 0.5rem;
      margin-top: 0.5rem;
    }
  `,
})
export class ReportDialog {
  private readonly api = inject(ReportsApi);
  private readonly messages = inject(MessageService);

  readonly post = input<PostSummary | null>(null);
  readonly closed = output<void>();

  protected readonly categories = [...REASON_CATEGORIES];
  protected readonly max = MAX_REASON_LENGTH;

  protected readonly category = signal<ReasonCategory>('Spam');
  protected readonly text = signal('');
  protected readonly sending = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    // A fresh form for every post.
    effect(() => {
      this.post();
      this.category.set('Spam');
      this.text.set('');
      this.error.set(null);
    });
  }

  protected edit(value: string): void {
    this.text.set(value);
    this.error.set(null);
  }

  protected close(): void {
    if (!this.sending()) this.closed.emit();
  }

  protected async submit(cited: PostSummary): Promise<void> {
    if (this.sending()) return;
    const problem = reasonTextError(this.text());
    this.error.set(problem);
    if (problem !== null) return;

    this.sending.set(true);
    try {
      await firstValueFrom(
        this.api.submit({ postId: cited.id, category: this.category(), text: this.text() }),
      );
      this.messages.add({
        severity: 'success',
        summary: 'Report sent',
        detail: `Your report about ${cited.authorName} was recorded. Follow it under My account.`,
        life: 4000,
      });
      this.sending.set(false);
      this.closed.emit();
    } catch (error) {
      this.error.set(reportErrorMessage(error));
      this.sending.set(false);
    }
  }
}
