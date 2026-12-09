import { TestBed } from '@angular/core/testing';

import { AuthService } from '../../core/auth.service';
import { Home } from './home';

describe('Home', () => {
  function render(state: {
    user: { email: string; expiresAt: string } | null;
    unavailable: boolean;
  }) {
    TestBed.configureTestingModule({
      imports: [Home],
      providers: [
        {
          provide: AuthService,
          useValue: {
            user: () => state.user,
            unavailable: () => state.unavailable,
            loaded: () => true,
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(Home);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the signed-in user', () => {
    const page = render({
      user: { email: 'alice@forum.test', expiresAt: '2030-01-01T00:00:00Z' },
      unavailable: false,
    });

    expect(page.textContent).toContain('alice@forum.test');
  });

  it('says the server cannot be reached instead of rendering nothing', () => {
    const page = render({ user: null, unavailable: true });

    expect(page.textContent).toContain("can't reach the server");
    expect(page.textContent).toContain('Log in');
  });

  it('shows no warning when the server simply says signed out', () => {
    const page = render({ user: null, unavailable: false });

    expect(page.textContent).not.toContain("can't reach the server");
  });
});
