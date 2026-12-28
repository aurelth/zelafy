import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ChoiceGroup } from '../../shared/ui/choice-group/choice-group';
import { DayField } from '../../shared/ui/day-field/day-field';
import { Notice } from '../../shared/ui/notice/notice';
import { PillChecks } from '../../shared/ui/pill-checks/pill-checks';
import { OrderDraft } from './order-draft';
import { PERIODS, TIMINGS } from './order-texts';
import { DayPeriod, ORDER_LIMITS, OrderTiming } from './order.models';

/** "Quando?": o quanto antes, um dia (com o calendário e o período) ou flexível. */
@Component({
  selector: 'zf-order-when',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ChoiceGroup, DayField, Notice, PillChecks],
  host: { class: 'flex flex-col gap-3' },
  template: `
    <h2 id="when-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">Quando?</h2>
    <zf-choice-group
      compact
      labelledBy="when-title"
      [describedBy]="draft.timingProblem() ? 'when-problem' : null"
      [options]="timings"
      [value]="draft.timing()"
      (valueChange)="chooseTiming($event)"
    />
    @if (draft.timingProblem(); as text) {
      <zf-notice id="when-problem" kind="error">{{ text }}</zf-notice>
    }
    @if (draft.timing() === 'date') {
      <zf-day-field
        label="Data desejada"
        [daysAhead]="daysAhead"
        [describedBy]="draft.dateProblem() ? 'date-problem' : null"
        [(value)]="draft.date"
      />
      @if (draft.dateProblem(); as text) {
        <zf-notice id="date-problem" kind="error">{{ text }}</zf-notice>
      }
      <zf-pill-checks
        single
        labelledBy="period-label"
        [options]="periods"
        [value]="[draft.period()]"
        (valueChange)="choosePeriod($event)"
      />
      <span id="period-label" class="sr-only">Período do dia</span>
    }
  `,
})
export class OrderWhen {
  protected readonly draft = inject(OrderDraft);
  protected readonly timings = TIMINGS;
  protected readonly periods = PERIODS;
  protected readonly daysAhead = ORDER_LIMITS.daysAhead;

  protected chooseTiming(timing: string | null): void {
    this.draft.chooseTiming(timing as OrderTiming);
  }

  protected choosePeriod([period]: readonly string[]): void {
    this.draft.period.set(period as DayPeriod);
  }
}
