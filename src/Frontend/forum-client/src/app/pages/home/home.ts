import { Component, inject } from '@angular/core';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';
import { Message } from 'primeng/message';

import { AuthService } from '../../core/auth.service';
import { Feed } from '../../features/posts/feed';

@Component({
  selector: 'app-home',
  imports: [Button, Card, Message, Feed],
  template: `
    @if (auth.unavailable()) {
      <p-message severity="warn" styleClass="mb">
        We can't reach the server right now, so you may be shown as signed out. Try again in a
        moment.
      </p-message>
    }
    @if (auth.user()) {
      <app-feed />
    } @else {
      <p-card header="Welcome to the Forum">
        <p>Sign in to read and write posts.</p>
        <div class="actions">
          <p-button label="Log in" icon="pi pi-sign-in" (onClick)="auth.login()" />
          <p-button label="Register" severity="secondary" (onClick)="auth.register()" />
        </div>
      </p-card>
    }
  `,
  styles: `
    :host ::ng-deep .mb {
      margin-bottom: 1rem;
    }
    .actions {
      display: flex;
      gap: 0.75rem;
    }
  `,
})
export class Home {
  protected readonly auth = inject(AuthService);
}
