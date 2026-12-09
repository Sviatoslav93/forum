import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';

import { AuthService } from './auth.service';
import { unauthorizedInterceptor } from './unauthorized.interceptor';

describe('unauthorizedInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let load: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    load = vi.fn().mockResolvedValue(undefined);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([unauthorizedInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { load } },
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  async function fail(url: string, status: number) {
    const call = firstValueFrom(http.get(url)).catch(() => undefined);
    backend.expectOne(url).flush(null, { status, statusText: 'x' });
    await call;
  }

  it('asks who is signed in after a 401 from an API call', async () => {
    await fail('/api/posts', 401);

    expect(load).toHaveBeenCalledOnce();
  });

  it('leaves a 401 from /bff/user alone, since that is how load() learns it', async () => {
    await fail('/bff/user', 401);

    expect(load).not.toHaveBeenCalled();
  });

  it('ignores other errors', async () => {
    await fail('/api/posts', 403);
    await fail('/api/posts', 500);

    expect(load).not.toHaveBeenCalled();
  });
});
