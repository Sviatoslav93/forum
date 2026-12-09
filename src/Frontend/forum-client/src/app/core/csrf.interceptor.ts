import { HttpInterceptorFn } from '@angular/common/http';

// The BFF rejects /api and /bff calls without this header. Other sites can't add a custom header
// without a CORS preflight, which the BFF never allows, so it proves the call came from this app.
export const csrfInterceptor: HttpInterceptorFn = (req, next) =>
  next(req.clone({ setHeaders: { 'X-CSRF': '1' } }));
