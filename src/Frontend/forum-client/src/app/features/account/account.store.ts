import { Injectable, WritableSignal, inject, signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';

import { AccountApi, MyStanding, SubmittedReport } from './account.api';

// One part of the page: loading, loaded with its value, or failed.
export type Loadable<T> =
  { status: 'loading' } | { status: 'loaded'; value: T } | { status: 'error' };

export const REPORTS_ERROR = "We can't load your standing and reports right now.";

// The account page's state. Provided by the page, not root, so it is fresh each time the page opens.
// The three calls go to two services and fail on their own: a Moderation outage leaves the post
// count showing, and the reverse. A 401 is handled once, by unauthorizedInterceptor.
@Injectable()
export class AccountStore {
  private readonly api = inject(AccountApi);

  private readonly _standing = signal<Loadable<MyStanding>>({ status: 'loading' });
  private readonly _submitted = signal<Loadable<SubmittedReport[]>>({ status: 'loading' });
  private readonly _postCount = signal<Loadable<number>>({ status: 'loading' });

  readonly standing = this._standing.asReadonly();
  readonly submitted = this._submitted.asReadonly();
  readonly postCount = this._postCount.asReadonly();

  async load(): Promise<void> {
    await Promise.all([this.loadReports(), fill(this._postCount, this.api.postCount())]);
  }

  // "Try again" after Moderation failed: both of its parts.
  loadReports(): Promise<unknown> {
    return Promise.all([
      fill(this._standing, this.api.standing()),
      fill(this._submitted, this.api.submittedReports()),
    ]);
  }
}

async function fill<T>(state: WritableSignal<Loadable<T>>, request: Observable<T>): Promise<void> {
  state.set({ status: 'loading' });
  try {
    state.set({ status: 'loaded', value: await firstValueFrom(request) });
  } catch {
    state.set({ status: 'error' });
  }
}
