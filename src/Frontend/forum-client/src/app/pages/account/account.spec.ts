import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';

import { AuthService } from '../../core/auth.service';
import { MyStanding } from '../../features/account/account.api';
import { REPORTS_ERROR } from '../../features/account/account.store';
import { Account } from './account';

const alice = { id: 'alice-id', email: 'alice@forum.test', expiresAt: '2030-01-01T10:00:00Z' };

function standing(overrides: Partial<MyStanding> = {}): MyStanding {
  return {
    blocked: false,
    blockedAt: null,
    validReporterCount: 0,
    pendingCount: 0,
    blockThreshold: 5,
    thresholdReachedAt: null,
    reports: [],
    ...overrides,
  };
}

// p-tablist watches its size; jsdom has no ResizeObserver.
class NoopResizeObserver {
  observe(): void {}
  unobserve(): void {}
  disconnect(): void {}
}

describe('Account page', () => {
  let backend: HttpTestingController;

  beforeAll(() => {
    globalThis.ResizeObserver ??= NoopResizeObserver as unknown as typeof ResizeObserver;
  });

  function render() {
    TestBed.configureTestingModule({
      imports: [Account],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
        { provide: AuthService, useValue: { user: () => alice, loaded: () => true } },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(Account);
    fixture.detectChanges();
    return fixture;
  }

  async function answer(
    fixture: ReturnType<typeof render>,
    me: MyStanding | 'fail',
    submitted: unknown[] = [],
  ) {
    const meRequest = backend.expectOne('/api/reports/me');
    if (me === 'fail') meRequest.flush(null, { status: 503, statusText: 'Down' });
    else meRequest.flush(me);
    backend.expectOne('/api/reports/submitted').flush({ items: submitted });
    backend.expectOne('/api/posts/mine/count').flush({ count: 12 });
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => backend.verify());

  it('shows the account from the session at once, the rest once loaded', async () => {
    const fixture = render();
    const before = fixture.nativeElement as HTMLElement;
    expect(before.textContent).toContain('alice@forum.test');
    expect(before.textContent).toContain('alice-id');

    const page = await answer(fixture, standing());

    expect(page.textContent).toContain('Active');
    expect(page.textContent).toContain('12');
    expect(page.textContent).toContain('Good standing');
    expect(page.textContent).toContain("You haven't reported anyone");
  });

  it('a blocked user sees the banner and the blocked tag', async () => {
    const fixture = render();

    const page = await answer(
      fixture,
      standing({
        blocked: true,
        blockedAt: '2026-12-09T18:05:00Z',
        validReporterCount: 5,
        thresholdReachedAt: '2026-12-09T18:05:00Z',
      }),
    );

    expect(page.textContent).toContain('Your account is blocked.');
    expect(page.textContent).toContain('Blocked since 9 Dec 2026');
  });

  it('when Moderation fails, the account card stays and a retry is offered', async () => {
    const fixture = render();

    const page = await answer(fixture, 'fail');

    expect(page.textContent).toContain(REPORTS_ERROR);
    expect(page.textContent).toContain('Status unknown');
    expect(page.textContent).toContain('12');
    expect(page.textContent).not.toContain('Reports I submitted');
  });
});
