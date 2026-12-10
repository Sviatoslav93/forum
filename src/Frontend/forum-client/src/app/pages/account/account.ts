import { NgTemplateOutlet } from '@angular/common';
import { Component, OnInit, computed, effect, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { Avatar } from 'primeng/avatar';
import { Badge } from 'primeng/badge';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';
import { Message } from 'primeng/message';
import { Skeleton } from 'primeng/skeleton';
import { Tab, TabList, TabPanel, TabPanels, Tabs } from 'primeng/tabs';
import { Tag } from 'primeng/tag';

import { AuthService } from '../../core/auth.service';
import { AccountStore, REPORTS_ERROR } from '../../features/account/account.store';
import { aboutMeItem, shortDate, submittedItem } from '../../features/account/account.view';
import { ReportItem } from '../../features/account/report-item';
import { StandingCard } from '../../features/account/standing-card';
import { avatarTone, fullTime } from '../../features/posts/post-item';

// The signed-in user's account: who they are, their standing toward the blocking threshold, and the
// reports they submitted and the ones about them (design/account). Each part loads and fails on its
// own; the email and ID come from the session and show at once.
@Component({
  selector: 'app-account',
  imports: [
    NgTemplateOutlet,
    RouterLink,
    Avatar,
    Badge,
    Button,
    Card,
    Message,
    Skeleton,
    Tabs,
    TabList,
    Tab,
    TabPanels,
    TabPanel,
    Tag,
    StandingCard,
    ReportItem,
  ],
  providers: [AccountStore],
  template: `
    @if (auth.user(); as user) {
      <a routerLink="/" class="back">← Back to the feed</a>
      <h1>My account</h1>

      @if (standingValue()?.blocked) {
        <p-message severity="error" class="mb">
          <div>
            <strong>Your account is blocked.</strong><br />
            You can't post or report, and once you sign out you can't sign in again.
          </div>
        </p-message>
      }

      <p-card class="mb">
        <div class="identity">
          <p-avatar
            [label]="user.email.slice(0, 2)"
            shape="circle"
            size="large"
            [style.background-color]="'var(--avatar-' + tone() + '-bg)'"
            [style.color]="'var(--avatar-' + tone() + '-fg)'"
            aria-hidden="true"
          />
          <div>
            <div class="email">{{ user.email }}</div>
            @switch (store.standing().status) {
              @case ('loading') {
                <p-skeleton width="4.5rem" height="1.5rem" />
              }
              @case ('error') {
                <p-tag value="Status unknown" severity="secondary" />
              }
              @default {
                @if (standingValue()?.blockedAt; as blockedAt) {
                  <p-tag
                    [value]="'Blocked since ' + date(blockedAt)"
                    severity="danger"
                    icon="pi pi-ban"
                  />
                } @else {
                  <p-tag value="Active" severity="success" icon="pi pi-check" />
                }
              }
            }
          </div>
        </div>
        <dl class="facts">
          <div>
            <dt>Posts</dt>
            <dd>
              @switch (store.postCount().status) {
                @case ('loading') {
                  <p-skeleton width="2rem" />
                }
                @case ('error') {
                  <span class="muted">Unavailable</span>
                }
                @default {
                  {{ postCount() }}
                }
              }
            </dd>
          </div>
          <div>
            <dt>Signed in until</dt>
            <dd>{{ time(user.expiresAt) }}</dd>
          </div>
          <div class="wide">
            <dt>User ID</dt>
            <dd>
              <span class="mono" [title]="user.id">{{ user.id }}</span>
              <p-button
                icon="pi pi-copy"
                text
                rounded
                size="small"
                severity="secondary"
                ariaLabel="Copy user ID"
                (onClick)="copy(user.id)"
              />
            </dd>
          </div>
        </dl>
      </p-card>

      @if (reportsFailed()) {
        <p-message severity="warn" class="mb">
          <div class="retry">
            <span>{{ reportsError }}</span>
            <p-button label="Try again" text size="small" (onClick)="store.loadReports()" />
          </div>
        </p-message>
      } @else {
        @if (standingValue(); as standing) {
          <app-standing-card [standing]="standing" class="mb" />
        } @else {
          <p-card class="mb">
            <p-skeleton width="30%" height="1rem" class="sk" />
            <p-skeleton height="0.5rem" class="sk" />
            <p-skeleton width="50%" class="sk" />
          </p-card>
        }

        <p-tabs value="submitted" class="tabs">
          <p-tablist>
            <p-tab value="submitted">
              Reports I submitted
              @if (submittedItems(); as items) {
                <p-badge [value]="items.length" severity="secondary" />
              }
            </p-tab>
            <p-tab value="aboutMe">
              Reports about me
              @if (aboutMeItems(); as items) {
                <p-badge [value]="items.length" severity="secondary" />
              }
            </p-tab>
          </p-tablist>
          <p-tabpanels>
            <p-tabpanel value="submitted">
              @if (submittedItems(); as items) {
                @for (item of items; track item.id) {
                  <app-report-item [report]="item" />
                } @empty {
                  <div class="empty">
                    <strong>You haven't reported anyone</strong>
                    Use ⋯ → Report on a post that breaks the forum rules.
                  </div>
                }
              } @else {
                <ng-container *ngTemplateOutlet="loadingRows" />
              }
            </p-tabpanel>
            <p-tabpanel value="aboutMe">
              @if (aboutMeItems(); as items) {
                @for (item of items; track item.id) {
                  <app-report-item [report]="item" />
                } @empty {
                  <div class="empty">
                    <strong>Nobody has reported you</strong>
                    Keep it friendly.
                  </div>
                }
              } @else {
                <ng-container *ngTemplateOutlet="loadingRows" />
              }
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      }
    }

    <ng-template #loadingRows>
      @for (row of [1, 2]; track row) {
        <div class="loading-row" aria-busy="true">
          <p-skeleton width="40%" class="sk" />
          <p-skeleton height="1.75rem" class="sk" />
        </div>
      }
    </ng-template>
  `,
  styles: `
    .back {
      display: inline-block;
      margin-bottom: 0.5rem;
      font-size: 0.875rem;
      color: var(--p-primary-color);
      text-decoration: none;
    }
    h1 {
      margin: 0 0 1rem;
      font-size: 1.5rem;
    }
    :host ::ng-deep .mb {
      display: block;
      margin-bottom: 1rem;
    }
    :host ::ng-deep .sk {
      margin: 0.375rem 0;
    }
    .identity p-avatar {
      flex: none;
      font-weight: 600;
      text-transform: uppercase;
    }
    .identity {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      margin-bottom: 1rem;
    }
    .email {
      font-size: 1.125rem;
      font-weight: 600;
      overflow-wrap: anywhere;
      margin-bottom: 0.25rem;
    }
    .facts {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 0.75rem 1.5rem;
      margin: 0;
    }
    .facts .wide {
      grid-column: 1 / -1;
      min-width: 0;
    }
    dt {
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    dd {
      display: flex;
      align-items: center;
      gap: 0.25rem;
      min-width: 0;
      margin: 0.125rem 0 0;
    }
    .mono {
      font-family: ui-monospace, 'Cascadia Code', Consolas, monospace;
      font-size: 0.8125rem;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .muted {
      color: var(--p-text-muted-color);
    }
    .retry {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      width: 100%;
    }
    :host ::ng-deep .tabs {
      border-radius: var(--p-content-border-radius);
      overflow: hidden;
    }
    :host ::ng-deep .p-tabpanels {
      padding: 0;
    }
    app-report-item + app-report-item {
      display: block;
      border-top: 1px solid var(--p-content-border-color);
    }
    .empty {
      padding: 2rem 1rem;
      text-align: center;
      color: var(--p-text-muted-color);
    }
    .empty strong {
      display: block;
      margin-bottom: 0.25rem;
      color: var(--p-text-color);
    }
    .loading-row {
      padding: 0.875rem 1rem;
    }
  `,
})
export class Account implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly store = inject(AccountStore);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  protected readonly reportsError = REPORTS_ERROR;

  protected readonly tone = computed(() => avatarTone(this.auth.user()?.id ?? ''));

  protected readonly standingValue = computed(() => {
    const standing = this.store.standing();
    return standing.status === 'loaded' ? standing.value : null;
  });

  protected readonly postCount = computed(() => {
    const count = this.store.postCount();
    return count.status === 'loaded' ? count.value : null;
  });

  protected readonly reportsFailed = computed(
    () => this.store.standing().status === 'error' || this.store.submitted().status === 'error',
  );

  protected readonly submittedItems = computed(() => {
    const submitted = this.store.submitted();
    return submitted.status === 'loaded' ? submitted.value.map((r) => submittedItem(r)) : null;
  });

  protected readonly aboutMeItems = computed(
    () => this.standingValue()?.reports.map((r) => aboutMeItem(r)) ?? null,
  );

  constructor() {
    // The session can end while the page is open (a 401 makes AuthService ask again).
    effect(() => {
      if (this.auth.loaded() && !this.auth.user()) void this.router.navigateByUrl('/');
    });
  }

  ngOnInit(): void {
    void this.store.load();
  }

  protected time(iso: string): string {
    return fullTime(iso);
  }

  protected date(iso: string): string {
    return shortDate(iso);
  }

  protected async copy(id: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(id);
      this.messages.add({ severity: 'success', summary: 'User ID copied', life: 2000 });
    } catch {
      this.messages.add({ severity: 'warn', summary: "Couldn't copy the user ID", life: 3000 });
    }
  }
}
