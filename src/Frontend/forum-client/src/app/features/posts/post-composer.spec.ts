import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { MAX_POST_LENGTH, PostComposer } from './post-composer';

@Component({
  imports: [PostComposer],
  template: `
    <app-post-composer
      [(text)]="text"
      [publishing]="publishing()"
      [serverError]="serverError()"
      (submitted)="sent.push($event)"
    />
  `,
})
class Host {
  readonly text = signal('');
  readonly publishing = signal(false);
  readonly serverError = signal<string | null>(null);
  readonly sent: string[] = [];
}

describe('PostComposer', () => {
  async function render() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const textarea = page.querySelector('textarea')!;
    return {
      host: fixture.componentInstance,
      page,
      async type(value: string) {
        textarea.value = value;
        textarea.dispatchEvent(new Event('input'));
        await fixture.whenStable();
      },
      async submit() {
        page.querySelector('form')!.dispatchEvent(new Event('submit'));
        await fixture.whenStable();
      },
      async set(change: () => void) {
        change();
        await fixture.whenStable();
      },
    };
  }

  it('emits the text as written', async () => {
    const view = await render();

    await view.type('  Hello\nworld  ');
    await view.submit();

    expect(view.host.sent).toEqual(['  Hello\nworld  ']);
    expect(view.page.querySelector('[role=alert]')).toBeNull();
  });

  it('refuses whitespace only, without emitting', async () => {
    const view = await render();

    await view.type(' \n\t ');
    await view.submit();

    expect(view.host.sent).toEqual([]);
    expect(view.page.textContent).toContain('Write something before posting.');
  });

  it('refuses a post over the limit and says by how much', async () => {
    const view = await render();

    await view.type('x'.repeat(MAX_POST_LENGTH + 1));
    await view.submit();

    expect(view.host.sent).toEqual([]);
    expect(view.page.textContent).toContain('Shorten yours by 1.');
    expect(view.page.querySelector('.counter.over')).not.toBeNull();
  });

  it('accepts exactly the limit', async () => {
    const view = await render();

    await view.type('x'.repeat(MAX_POST_LENGTH));
    await view.submit();

    expect(view.host.sent).toHaveLength(1);
  });

  it('counts characters as they are typed', async () => {
    const view = await render();

    await view.type('Hello');

    expect(view.page.querySelector('#post-counter')!.textContent!.trim()).toBe(
      `5 / ${MAX_POST_LENGTH}`,
    );
  });

  it('hides its own error once the text changes', async () => {
    const view = await render();
    await view.type(' ');
    await view.submit();

    await view.type('Better');

    expect(view.page.querySelector('[role=alert]')).toBeNull();
  });

  it("shows the server's error", async () => {
    const view = await render();

    await view.set(() => view.host.serverError.set('Post content must be 1-5000 characters.'));

    expect(view.page.textContent).toContain('Post content must be 1-5000 characters.');

    await view.type('Edited');
    expect(view.page.querySelector('[role=alert]')).toBeNull();
  });

  it('keeps the text until the parent clears it, and does not resend while publishing', async () => {
    const view = await render();
    await view.type('Hello');
    await view.set(() => view.host.publishing.set(true));

    await view.submit();

    expect(view.host.sent).toEqual([]);
    expect(view.page.querySelector('textarea')!.value).toBe('Hello');

    await view.set(() => view.host.text.set(''));
    expect(view.page.querySelector('textarea')!.value).toBe('');
  });
});
