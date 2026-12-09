import { TestBed } from '@angular/core/testing';

import { PostItem, avatarTone, relativeTime } from './post-item';

describe('relativeTime', () => {
  const now = new Date('2026-12-09T11:00:00Z');

  it.each([
    ['2026-12-09T10:59:30Z', 'now'],
    ['2026-12-09T10:58:00Z', '2m'],
    ['2026-12-09T08:00:00Z', '3h'],
    ['2026-12-08T09:00:00Z', '8 Dec'],
    ['2025-12-01T09:00:00Z', '1 Dec 2025'],
  ])('%s is shown as %s', (iso, expected) => {
    expect(relativeTime(iso, now)).toBe(expected);
  });
});

describe('avatarTone', () => {
  it('gives an author the same tone every time', () => {
    expect(avatarTone('0193a0f0-aaaa')).toBe(avatarTone('0193a0f0-aaaa'));
  });
});

describe('PostItem', () => {
  it('shows the content as text, never as HTML, and the time with its full date', async () => {
    const fixture = TestBed.createComponent(PostItem);
    fixture.componentRef.setInput('post', {
      id: '1',
      authorId: 'a',
      authorName: 'bob@forum.test',
      content: '<img src=x onerror=alert(1)>',
      createdAt: '2026-12-08T17:20:00Z',
    });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('img')).toBeNull();
    expect(page.querySelector('.content')!.textContent).toBe('<img src=x onerror=alert(1)>');
    expect(page.querySelector('.author')!.textContent).toBe('bob@forum.test');
    const time = page.querySelector('time')!;
    expect(time.getAttribute('datetime')).toBe('2026-12-08T17:20:00Z');
    expect(time.title).toContain('2026');
  });
});
