import { Component, computed, input, linkedSignal, model, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';
import { Message } from 'primeng/message';
import { Textarea } from 'primeng/textarea';

// Same rule as Discussions' PostContent: 1-5000 characters, not only whitespace.
export const MAX_POST_LENGTH = 5000;

export function postContentError(content: string): string | null {
  if (content.trim().length === 0) return 'Write something before posting.';
  if (content.length > MAX_POST_LENGTH) {
    const over = content.length - MAX_POST_LENGTH;
    return `Posts can be up to ${MAX_POST_LENGTH} characters. Shorten yours by ${over}.`;
  }
  return null;
}

// The new-post box. It checks the text and emits it; the parent publishes it, and clears `text`
// only after a success, so a failed post keeps what the user wrote.
@Component({
  selector: 'app-post-composer',
  imports: [FormsModule, Button, Card, Message, Textarea],
  template: `
    <p-card>
      <form (ngSubmit)="submit()">
        <textarea
          pTextarea
          autoResize
          rows="3"
          name="content"
          aria-label="New post"
          aria-describedby="post-counter"
          placeholder="What's on your mind?"
          [ngModel]="text()"
          (ngModelChange)="edit($event)"
          [invalid]="!!error()"
        ></textarea>
        <div class="footer">
          <span id="post-counter" class="counter" [class.over]="over()">
            {{ text().length }} / {{ max }}
          </span>
          <p-button type="submit" label="Post" [loading]="publishing()" />
        </div>
        @if (error(); as message) {
          <p-message severity="error" role="alert" styleClass="error">{{ message }}</p-message>
        }
      </form>
    </p-card>
  `,
  styles: `
    textarea {
      width: 100%;
      resize: none;
    }
    .footer {
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-top: 0.5rem;
    }
    .counter {
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .counter.over {
      color: var(--p-red-500);
      font-weight: 600;
    }
    :host ::ng-deep .error {
      margin-top: 0.5rem;
    }
  `,
})
export class PostComposer {
  protected readonly max = MAX_POST_LENGTH;

  readonly text = model('');
  readonly publishing = input(false);
  // Why the server refused the last post, if it did.
  readonly serverError = input<string | null>(null);
  readonly submitted = output<string>();

  // Both shown until the text changes: the browser's own check after a refused submit, and the
  // server's answer (reset whenever the parent passes a new one).
  private readonly localError = signal<string | null>(null);
  private readonly shownServerError = linkedSignal(() => this.serverError());

  protected readonly over = computed(() => this.text().length > MAX_POST_LENGTH);
  protected readonly error = computed(() => this.localError() ?? this.shownServerError());

  protected edit(value: string): void {
    this.text.set(value);
    this.localError.set(null);
    this.shownServerError.set(null);
  }

  protected submit(): void {
    if (this.publishing()) return;
    const content = this.text();
    const problem = postContentError(content);
    this.localError.set(problem);
    if (problem === null) this.submitted.emit(content);
  }
}
