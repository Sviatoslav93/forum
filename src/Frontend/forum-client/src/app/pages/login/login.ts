import { Component, inject, input } from '@angular/core';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';
import { Message } from 'primeng/message';

import { AuthService } from '../../core/auth.service';

// Where the BFF sends the browser when a sign-in fails (/login?error=signin&returnUrl=...).
@Component({
  selector: 'app-login',
  imports: [Button, Card, Message],
  template: `
    <p-card header="Log in">
      @if (error() === 'signin') {
        <p-message severity="error" styleClass="mb"
          >Signing in didn't work. Please try again.</p-message
        >
      }
      <p-button
        label="Try again"
        icon="pi pi-sign-in"
        (onClick)="auth.login('/' + (returnUrl() ?? ''))"
      />
    </p-card>
  `,
  styles: `
    :host ::ng-deep .mb {
      margin-bottom: 1rem;
    }
  `,
})
export class Login {
  protected readonly auth = inject(AuthService);

  // Bound from the query string (withComponentInputBinding).
  readonly error = input<string>();
  readonly returnUrl = input<string>();
}
