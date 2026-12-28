import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Calendar } from '../../shared/ui/calendar/calendar';
import { ChoiceGroup } from '../../shared/ui/choice-group/choice-group';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { Overlay } from '../../shared/ui/overlay/overlay';
import { PillChecks } from '../../shared/ui/pill-checks/pill-checks';
import { CalendarDay, addDays, dayOf, sayDay, sayDayInFull } from '../../shared/util/calendar-day';
import { WIDE_QUERY, mediaQuery } from '../../shared/util/media-query';
import { OrderDraft } from './order-draft';
import { PERIODS, TIMINGS } from './order-texts';
import { DayPeriod, ORDER_LIMITS, OrderTiming } from './order.models';

/**
 * "Quando?": o quanto antes, um dia (com o calendário e o período) ou flexível. O calendário é um painel embaixo do campo na
 * web e uma folha no celular; fecha ao escolher, com Esc e ao tocar fora.
 */
@Component({
  selector: 'zf-order-when',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Calendar, ChoiceGroup, Icon, Notice, Overlay, PillChecks],
  host: {
    class: 'flex flex-col gap-3',
    '(document:click)': 'closeOnOutsideClick($event)',
    '(keydown.escape)': 'escape($event)',
  },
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
      <div #anchor class="flex flex-col gap-1.5">
        <span id="date-label" class="text-ink-muted text-xs font-bold">Data desejada</span>
        <button
          #field
          type="button"
          id="date-field"
          aria-haspopup="dialog"
          aria-labelledby="date-label date-field"
          class="bg-surface box-border flex h-[60px] w-full cursor-pointer items-center justify-between rounded-[14px] border-[1.5px] px-4 text-[17px] font-semibold"
          [class]="
            (draft.dateProblem() ? 'border-danger ' : 'border-field-line ') +
            (draft.date() ? 'text-ink' : 'text-ink-muted')
          "
          [attr.aria-expanded]="open()"
          [attr.aria-describedby]="draft.dateProblem() ? 'date-problem' : null"
          (click)="toggle()"
        >
          {{ dateText() }}
          <zf-icon name="calendar" class="text-ink-muted" />
        </button>
        @if (open() && wide()) {
          <div
            role="dialog"
            aria-label="Escolha a data"
            class="border-line bg-surface mt-1.5 box-border w-[380px] max-w-full rounded-[18px] border p-4 shadow-[var(--zf-popup-shadow)]"
          >
            <zf-calendar
              [value]="draft.date()"
              [min]="today"
              [max]="last"
              [today]="today"
              (picked)="pick($event)"
            />
          </div>
        }
      </div>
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
    @if (open() && !wide()) {
      <zf-overlay labelledBy="calendar-title" (dismissed)="open.set(false)">
        <div class="flex items-center justify-between gap-3">
          <div class="flex flex-col gap-0.5">
            <h2 id="calendar-title" class="m-0 text-xl leading-[1.2] tracking-[-0.02em]">
              Escolha a data
            </h2>
            <span class="text-ink-muted text-[13px] leading-[1.4]">{{ todayText }}</span>
          </div>
          <button
            type="button"
            aria-label="Fechar"
            class="text-ink-muted flex size-11 cursor-pointer items-center justify-center rounded-xl"
            (click)="open.set(false)"
          >
            <zf-icon name="x" [size]="22" [strokeWidth]="2.2" />
          </button>
        </div>
        <zf-calendar
          [value]="draft.date()"
          [min]="today"
          [max]="last"
          [today]="today"
          (picked)="pick($event)"
        />
      </zf-overlay>
    }
  `,
})
export class OrderWhen {
  protected readonly draft = inject(OrderDraft);
  private readonly injector = inject(Injector);
  private readonly anchor = viewChild<ElementRef<HTMLElement>>('anchor');
  private readonly field = viewChild<ElementRef<HTMLButtonElement>>('field');
  private readonly calendar = viewChild(Calendar);

  protected readonly timings = TIMINGS;
  protected readonly periods = PERIODS;
  protected readonly today = dayOf(new Date());
  protected readonly last = addDays(this.today, ORDER_LIMITS.daysAhead);
  protected readonly todayText = `Hoje é ${sayDayInFull(this.today)}.`;
  protected readonly wide = mediaQuery(WIDE_QUERY);
  protected readonly open = signal(false);
  protected readonly dateText = computed(() => {
    const date = this.draft.date();
    return date === null ? 'Escolha a data' : sayDay(date);
  });

  protected chooseTiming(timing: string | null): void {
    this.open.set(false);
    this.draft.chooseTiming(timing as OrderTiming);
  }

  protected choosePeriod([period]: readonly string[]): void {
    this.draft.period.set(period as DayPeriod);
  }

  protected toggle(): void {
    this.open.update((open) => !open);
    if (this.open()) {
      afterNextRender(
        () => {
          this.calendar()?.focus();
        },
        { injector: this.injector },
      );
    }
  }

  protected pick(day: CalendarDay): void {
    this.draft.date.set(day);
    this.close();
  }

  protected escape(event: Event): void {
    if (this.open() && this.wide()) {
      event.preventDefault();
      this.close();
    }
  }

  /** Só o painel da web: a folha do celular tem o próprio fundo para tocar. */
  protected closeOnOutsideClick(event: Event): void {
    if (
      this.open() &&
      this.wide() &&
      !this.anchor()?.nativeElement.contains(event.target as Node)
    ) {
      this.open.set(false);
    }
  }

  private close(): void {
    this.open.set(false);
    this.field()?.nativeElement.focus();
  }
}
