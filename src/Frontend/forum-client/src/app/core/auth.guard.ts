import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { AuthService } from './auth.service';

// Pages for signed-in users only. AuthService has loaded before the first navigation
// (provideAppInitializer), so user() is already known here. Signed out: back to the home page,
// which offers to log in.
export const authGuard: CanActivateFn = () =>
  inject(AuthService).user() ? true : inject(Router).createUrlTree(['/']);
