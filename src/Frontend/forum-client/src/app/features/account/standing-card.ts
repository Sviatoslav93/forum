import { Component, computed, input } from '@angular/core';
import { Card } from 'primeng/card';
import { MeterGroup } from 'primeng/metergroup';
import { MeterItem } from 'primeng/types/metergroup';
import { Tag } from 'primeng/tag';

import { fullTime } from '../posts/post-item';
import { MyStanding } from './account.api';
import { STANDING_TAGS, standingLevel } from './account.view';

// How close the user is to the blocking threshold: reports that count fill the meter, reports in
// review show as a lighter segment after them.
@Component({
  selector: 'app-standing-card',
  imports: [Card, MeterGroup, Tag],
  template: `
    @let s = standing();
    <p-card>
      <div class="head">
        <h2>Your standing</h2>
        <p-tag [value]="tag().label" [severity]="tag().severity" />
      </div>
      <p-metergroup [value]="meter()" [max]="s.blockThreshold">
        <!-- Our own labels below, not the meter's legend. -->
        <ng-template #label />
      </p-metergroup>
      <div class="labels">
        <span>{{ summary() }}</span>
        <span>
          @if (s.thresholdReachedAt) {
            Threshold reached {{ time(s.thresholdReachedAt) }}
          } @else {
            Blocked at {{ s.blockThreshold }}
          }
        </span>
      </div>
      @if (level() === 'atRisk') {
        <p class="explain">
          When reports from {{ s.blockThreshold }} different people are upheld, your account is
          blocked and you can no longer post or report.
        </p>
      }
    </p-card>
  `,
  styles: `
    .head {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 0.75rem;
      margin-bottom: 0.75rem;
    }
    h2 {
      margin: 0;
      font-size: 1rem;
    }
    .labels {
      display: flex;
      justify-content: space-between;
      gap: 1rem;
      margin-top: 0.375rem;
      font-size: 0.75rem;
      color: var(--p-text-muted-color);
    }
    .explain {
      margin: 0.75rem 0 0;
    }
  `,
})
export class StandingCard {
  readonly standing = input.required<MyStanding>();

  protected readonly level = computed(() => standingLevel(this.standing()));
  protected readonly tag = computed(() => STANDING_TAGS[this.level()]);
  // Past the threshold the meter is simply full.
  protected readonly counted = computed(() =>
    Math.min(this.standing().validReporterCount, this.standing().blockThreshold),
  );

  protected readonly meter = computed<MeterItem[]>(() => {
    const { pendingCount, blockThreshold } = this.standing();
    const counted = this.counted();
    const color =
      this.level() === 'blocked' ? 'var(--p-red-500)' : counted > 0 ? 'var(--p-yellow-500)' : '';
    const items: MeterItem[] = [];
    if (counted > 0) items.push({ label: 'Count against you', value: counted, color });
    const pending = Math.min(pendingCount, blockThreshold - counted);
    if (pending > 0)
      items.push({ label: 'In review', value: pending, color: 'var(--p-surface-400)' });
    return items;
  });

  protected readonly summary = computed(() => {
    const { validReporterCount, pendingCount, blockThreshold } = this.standing();
    const counted = `${validReporterCount} of ${blockThreshold} reports count against you`;
    return pendingCount > 0 ? `${counted} · ${pendingCount} in review` : counted;
  });

  protected time(iso: string): string {
    return fullTime(iso);
  }
}
