import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';

import { App } from './app';
import { AuthService } from './core/auth.service';

describe('App', () => {
  function render(user: { email: string; expiresAt: string } | null) {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        MessageService,
        { provide: AuthService, useValue: { user: () => user, loaded: () => true } },
      ],
    });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the signed-in user and a logout button', () => {
    const page = render({ email: 'alice@forum.test', expiresAt: '2030-01-01T00:00:00Z' });

    expect(page.textContent).toContain('alice@forum.test');
    expect(page.textContent).toContain('Log out');
  });

  it('shows login and register buttons when signed out', () => {
    const page = render(null);

    expect(page.textContent).toContain('Log in');
    expect(page.textContent).toContain('Register');
    expect(page.textContent).not.toContain('Log out');
  });

  it('offers a theme switch, signed in or not', () => {
    const page = render(null);

    expect(page.querySelector('[aria-label^="Switch to"]')).not.toBeNull();
  });
});
