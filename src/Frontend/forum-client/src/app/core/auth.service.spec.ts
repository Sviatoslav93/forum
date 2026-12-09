import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AuthService } from './auth.service';
import { csrfInterceptor } from './csrf.interceptor';

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([csrfInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads the signed-in user from the BFF, sending the CSRF header', async () => {
    const loading = auth.load();

    const request = http.expectOne('/bff/user');
    expect(request.request.headers.get('X-CSRF')).toBe('1');
    request.flush({ email: 'alice@forum.test', expiresAt: '2030-01-01T00:00:00Z' });
    await loading;

    expect(auth.loaded()).toBe(true);
    expect(auth.user()?.email).toBe('alice@forum.test');
    expect(auth.unavailable()).toBe(false);
  });

  it('treats 401 from the BFF as signed out', async () => {
    const loading = auth.load();

    http.expectOne('/bff/user').flush(null, { status: 401, statusText: 'Unauthorized' });
    await loading;

    expect(auth.loaded()).toBe(true);
    expect(auth.user()).toBeNull();
    expect(auth.unavailable()).toBe(false);
  });

  // load() runs before the app starts: if it threw, Angular would never render anything.
  it('does not fail when the BFF answers with an error, and reports it as unavailable', async () => {
    const loading = auth.load();

    http.expectOne('/bff/user').flush(null, { status: 504, statusText: 'Gateway Timeout' });
    await expect(loading).resolves.toBeUndefined();

    expect(auth.loaded()).toBe(true);
    expect(auth.user()).toBeNull();
    expect(auth.unavailable()).toBe(true);
  });

  it('does not fail when the BFF cannot be reached at all', async () => {
    const loading = auth.load();

    http.expectOne('/bff/user').error(new ProgressEvent('error'));
    await expect(loading).resolves.toBeUndefined();

    expect(auth.user()).toBeNull();
    expect(auth.unavailable()).toBe(true);
  });

  it('clears the unavailable flag once the BFF answers again', async () => {
    const first = auth.load();
    http.expectOne('/bff/user').flush(null, { status: 503, statusText: 'Service Unavailable' });
    await first;

    const second = auth.load();
    http.expectOne('/bff/user').flush(null, { status: 401, statusText: 'Unauthorized' });
    await second;

    expect(auth.unavailable()).toBe(false);
  });
});
