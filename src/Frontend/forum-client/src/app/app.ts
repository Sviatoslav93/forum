import { Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { Button } from 'primeng/button';
import { Toolbar } from 'primeng/toolbar';

import { AuthService } from './core/auth.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, Button, Toolbar],
  template: `
    <p-toolbar>
      <ng-template #start>
        <a routerLink="/" class="brand">Forum</a>
      </ng-template>
      <ng-template #end>
        @if (auth.user(); as user) {
          <span class="email">{{ user.email }}</span>
          <p-button
            label="Log out"
            icon="pi pi-sign-out"
            severity="secondary"
            text
            (onClick)="auth.logout()"
          />
        } @else {
          <p-button label="Log in" text (onClick)="auth.login()" />
          <p-button label="Register" text (onClick)="auth.register()" />
        }
      </ng-template>
    </p-toolbar>
    <main>
      <router-outlet />
    </main>
  `,
  styles: `
    .brand {
      font-weight: 700;
      font-size: 1.25rem;
      color: inherit;
      text-decoration: none;
    }
    .email {
      margin-right: 0.75rem;
      color: var(--p-text-muted-color);
    }
    main {
      max-width: 48rem;
      margin: 2rem auto;
      padding: 0 1rem;
    }
  `,
})
export class App {
  protected readonly auth = inject(AuthService);
}
