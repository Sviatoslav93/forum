import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';

import { AuthService } from './auth.service';

// A 401 from an /api call means the BFF has already ended the session (no session, or the API
// rejected the token). Ask the BFF again who is signed in, so the page switches to the welcome card
// and the toolbar to "Log in". /bff/user is left alone: a 401 there is how load() learns it.
export const unauthorizedInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  return next(req).pipe(
    tap({
      error: (error: unknown) => {
        if (
          error instanceof HttpErrorResponse &&
          error.status === 401 &&
          req.url.startsWith('/api/')
        ) {
          void auth.load();
        }
      },
    }),
  );
};
