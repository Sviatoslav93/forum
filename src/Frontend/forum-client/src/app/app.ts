import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Avatar } from 'primeng/avatar';
import { Button } from 'primeng/button';
import { Toast } from 'primeng/toast';
import { Toolbar } from 'primeng/toolbar';

import { AuthService } from './core/auth.service';
import { ThemeService } from './core/theme.service';
import { avatarTone } from './features/posts/post-item';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Avatar, Button, Toast, Toolbar],
  template: `
    <p-toolbar>
      <ng-template #start>
        <a routerLink="/" class="brand">Forum</a>
      </ng-template>
      <ng-template #end>
        <p-button
          [icon]="theme.mode() === 'dark' ? 'pi pi-sun' : 'pi pi-moon'"
          [ariaLabel]="theme.mode() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'"
          severity="secondary"
          text
          rounded
          styleClass="theme-toggle"
          (onClick)="theme.toggle()"
        />
        @if (auth.user(); as user) {
          <a
            routerLink="/account"
            routerLinkActive="active"
            ariaCurrentWhenActive="page"
            class="account-link"
            title="My account"
          >
            <p-avatar
              [label]="user.email.slice(0, 2)"
              shape="circle"
              [style.background-color]="'var(--avatar-' + tone(user.id) + '-bg)'"
              [style.color]="'var(--avatar-' + tone(user.id) + '-fg)'"
              aria-hidden="true"
            />
            {{ user.email }}
          </a>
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
    <p-toast position="top-right" />
  `,
  styles: `
    .brand {
      font-weight: 700;
      font-size: 1.25rem;
      color: inherit;
      text-decoration: none;
    }
    :host ::ng-deep .theme-toggle {
      margin-right: 0.5rem;
    }
    .account-link {
      display: inline-flex;
      align-items: center;
      gap: 0.375rem;
      margin-right: 0.5rem;
      padding: 0.25rem 0.5rem;
      border-radius: var(--p-content-border-radius);
      color: var(--p-text-muted-color);
      text-decoration: none;
    }
    .account-link:hover {
      background: var(--p-content-hover-background);
      color: var(--p-text-color);
    }
    .account-link.active {
      color: var(--p-primary-color);
      font-weight: 600;
    }
    .account-link p-avatar {
      width: 1.5rem;
      height: 1.5rem;
      font-size: 0.625rem;
      font-weight: 600;
      text-transform: uppercase;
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
  protected readonly theme = inject(ThemeService);
  protected readonly tone = avatarTone;
}
