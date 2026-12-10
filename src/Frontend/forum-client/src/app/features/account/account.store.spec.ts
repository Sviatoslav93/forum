import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { MyStanding } from './account.api';
import { AccountStore } from './account.store';

const standing: MyStanding = {
  blocked: false,
  blockedAt: null,
  validReporterCount: 1,
  pendingCount: 0,
  blockThreshold: 5,
  thresholdReachedAt: null,
  reports: [],
};

describe('AccountStore', () => {
  let store: AccountStore;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), AccountStore],
    });
    store = TestBed.inject(AccountStore);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('starts loading every part', () => {
    expect(store.standing().status).toBe('loading');
    expect(store.submitted().status).toBe('loading');
    expect(store.postCount().status).toBe('loading');
  });

  it('load fills the standing, the submitted reports and the post count', async () => {
    const loading = store.load();

    backend.expectOne('/api/reports/me').flush(standing);
    backend.expectOne('/api/reports/submitted').flush({ items: [] });
    backend.expectOne('/api/posts/mine/count').flush({ count: 12 });
    await loading;

    expect(store.standing()).toEqual({ status: 'loaded', value: standing });
    expect(store.submitted()).toEqual({ status: 'loaded', value: [] });
    expect(store.postCount()).toEqual({ status: 'loaded', value: 12 });
  });

  it('a Moderation failure leaves the post count loaded', async () => {
    const loading = store.load();

    backend.expectOne('/api/reports/me').flush(null, { status: 503, statusText: 'Down' });
    backend.expectOne('/api/reports/submitted').flush(null, { status: 503, statusText: 'Down' });
    backend.expectOne('/api/posts/mine/count').flush({ count: 3 });
    await loading;

    expect(store.standing().status).toBe('error');
    expect(store.submitted().status).toBe('error');
    expect(store.postCount()).toEqual({ status: 'loaded', value: 3 });
  });

  it('loadReports asks Moderation again, and not Discussions', async () => {
    const loading = store.load();
    backend.expectOne('/api/reports/me').flush(null, { status: 500, statusText: 'Error' });
    backend.expectOne('/api/reports/submitted').flush({ items: [] });
    backend.expectOne('/api/posts/mine/count').flush({ count: 3 });
    await loading;

    const retry = store.loadReports();
    expect(store.standing().status).toBe('loading');
    backend.expectOne('/api/reports/me').flush(standing);
    backend.expectOne('/api/reports/submitted').flush({ items: [] });
    backend.expectNone('/api/posts/mine/count');
    await retry;

    expect(store.standing().status).toBe('loaded');
  });
});
