import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface User {
  id: string; // the token's "sub"
  email: string;
  expiresAt: string;
}

interface LogoutResponse {
  logoutUrl: string | null;
}

// The signed-in user, as the BFF reports it. The browser never holds a token: the BFF keeps it in
// the forum.session cookie (HttpOnly), and this service only asks who is signed in.
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  private readonly state = signal<{ loaded: boolean; user: User | null; unavailable: boolean }>({
    loaded: false,
    user: null,
    unavailable: false,
  });

  readonly loaded = computed(() => this.state().loaded);
  readonly user = computed(() => this.state().user);
  // The BFF could not say who is signed in (down, restarting, or an error answer).
  readonly unavailable = computed(() => this.state().unavailable);

  // Runs before the app starts (provideAppInitializer), so it never throws: a failure here would
  // leave a blank page. Any answer but 200 or 401 shows the app signed out, with a warning.
  async load(): Promise<void> {
    try {
      const user = await firstValueFrom(this.http.get<User>('/bff/user'));
      this.state.set({ loaded: true, user, unavailable: false });
    } catch (error) {
      const signedOut = error instanceof HttpErrorResponse && error.status === 401;
      if (!signedOut) {
        console.error('Loading the signed-in user failed.', error);
      }
      this.state.set({ loaded: true, user: null, unavailable: !signedOut });
    }
  }

  // Sign-in and registration happen on the identity provider's pages: full-page navigations.
  login(returnUrl = '/'): void {
    window.location.assign(`/bff/login?returnUrl=${encodeURIComponent(returnUrl)}`);
  }

  register(returnUrl = '/'): void {
    window.location.assign(`/bff/register?returnUrl=${encodeURIComponent(returnUrl)}`);
  }

  // Ends the BFF session, then the identity provider's session (it redirects back here).
  async logout(): Promise<void> {
    // Unsent text is kept per tab (Feed); don't hand it to whoever signs in next.
    try {
      sessionStorage.removeItem('forum-draft');
    } catch {
      // no storage
    }
    const response = await firstValueFrom(this.http.post<LogoutResponse>('/bff/logout', null));
    this.state.set({ loaded: true, user: null, unavailable: false });
    window.location.assign(response.logoutUrl ?? '/');
  }
}
