import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
} from '@angular/core';
import {
  CalendarDay,
  addDays,
  addMonths,
  dayNumber,
  firstOfMonth,
  sayDay,
  sayMonth,
  weeksOfMonth,
} from '../../util/calendar-day';
import { Icon } from '../icon/icon';

const WEEKDAYS = [
  { short: 'D', full: 'domingo' },
  { short: 'S', full: 'segunda' },
  { short: 'T', full: 'terça' },
  { short: 'Q', full: 'quarta' },
  { short: 'Q', full: 'quinta' },
  { short: 'S', full: 'sexta' },
  { short: 'S', full: 'sábado' },
] as const;

/** Quantos dias cada seta do teclado anda. */
const STEPS: Readonly<Partial<Record<string, number>>> = {
  ArrowLeft: -1,
  ArrowRight: 1,
  ArrowUp: -7,
  ArrowDown: 7,
};

/**
 * Um mês para escolher um dia (desenho aprovado em 2026-12-28), do primeiro dia permitido ao último. Vai num painel embaixo
 * do campo (web) ou numa folha (celular): quem usa cuida disso.
 *
 * Teclado: só um dia entra na ordem do Tab; as setas andam um dia ou uma semana, Page Up e Page Down andam um mês, e Enter
 * ou Espaço escolhem.
 */
@Component({
  selector: 'zf-calendar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: { class: 'flex flex-col gap-2' },
  template: `
    <div class="flex items-center justify-between">
      <button
        type="button"
        aria-label="Mês anterior"
        [class]="arrow"
        [disabled]="!hasBefore()"
        (click)="turn(-1)"
      >
        <zf-icon name="chevron-left" [size]="22" [strokeWidth]="2.2" />
      </button>
      <span class="text-base font-extrabold" aria-live="polite">{{ title() }}</span>
      <button
        type="button"
        aria-label="Próximo mês"
        [class]="arrow"
        [disabled]="!hasAfter()"
        (click)="turn(1)"
      >
        <zf-icon name="chevron-right" [size]="22" [strokeWidth]="2.2" />
      </button>
    </div>
    <div role="grid" [attr.aria-label]="title()" class="flex flex-col gap-1">
      <div role="row" [class]="row">
        @for (weekday of weekdays; track weekday.full) {
          <span
            role="columnheader"
            class="text-ink-muted text-center text-xs font-bold"
            [attr.aria-label]="weekday.full"
            >{{ weekday.short }}</span
          >
        }
      </div>
      @for (week of weeks(); track $index) {
        <div role="row" [class]="row">
          @for (day of week; track $index) {
            @if (day === null) {
              <span role="gridcell"></span>
            } @else {
              <span role="gridcell" class="flex" [attr.aria-selected]="day === value()">
                <button
                  type="button"
                  class="box-border h-11 w-full rounded-xl text-[15px]"
                  [class]="look(day)"
                  [disabled]="!allowed(day)"
                  [attr.data-day]="day"
                  [attr.aria-label]="say(day)"
                  [attr.aria-current]="day === today() ? 'date' : null"
                  [attr.tabindex]="day === active() ? 0 : -1"
                  (click)="picked.emit(day)"
                  (keydown)="onKey($event)"
                >
                  {{ number(day) }}
                </button>
              </span>
            }
          }
        </div>
      }
    </div>
  `,
})
export class Calendar {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly value = input<CalendarDay | null>(null);
  /** O primeiro e o último dia que dá para escolher. */
  readonly min = input.required<CalendarDay>();
  readonly max = input.required<CalendarDay>();
  readonly today = input<CalendarDay | null>(null);
  readonly picked = output<CalendarDay>();

  protected readonly weekdays = WEEKDAYS;
  protected readonly number = dayNumber;
  protected readonly say = sayDay;
  protected readonly row = 'grid grid-cols-7 items-center gap-x-0.5';
  protected readonly arrow =
    'text-ink disabled:text-ink-muted flex size-11 cursor-pointer items-center justify-center rounded-xl disabled:cursor-default disabled:opacity-50';

  /** O dia que o teclado alcança com o Tab: é dele o mês que está na tela. */
  protected readonly active = linkedSignal(() => this.value() ?? this.min());
  protected readonly title = computed(() => sayMonth(this.active()));
  protected readonly weeks = computed(() => weeksOfMonth(this.active()));
  protected readonly hasBefore = computed(() => firstOfMonth(this.active()) > this.min());
  protected readonly hasAfter = computed(() => firstOfMonth(this.active(), 1) <= this.max());

  /** Leva o foco ao dia que o Tab alcançaria: quem abre o calendário chama isto. */
  focus(): void {
    this.host.nativeElement
      .querySelector<HTMLButtonElement>(`[data-day="${this.active()}"]`)
      ?.focus();
  }

  protected allowed(day: CalendarDay): boolean {
    return day >= this.min() && day <= this.max();
  }

  protected look(day: CalendarDay): string {
    const edge = day === this.today() ? 'border-link border-[1.5px]' : 'border-0';
    if (day === this.value()) {
      return `${edge} bg-brand text-on-brand cursor-pointer font-bold`;
    }
    return this.allowed(day)
      ? `${edge} text-ink hover:bg-surface-soft cursor-pointer font-bold`
      : `${edge} text-ink-muted cursor-default font-medium`;
  }

  protected turn(months: 1 | -1): void {
    this.move(addMonths(this.active(), months));
  }

  protected onKey(event: KeyboardEvent): void {
    const day = this.target(event.key);
    if (day === null) {
      return;
    }
    event.preventDefault();
    this.move(day);
    // O dia novo pode ser de outro mês: o botão dele só existe depois de a tela ser desenhada.
    afterNextRender(
      () => {
        this.focus();
      },
      { injector: this.injector },
    );
  }

  /** O dia para onde a tecla leva, ou nulo se ela não é daqui. */
  private target(key: string): CalendarDay | null {
    if (key === 'PageUp' || key === 'PageDown') {
      return addMonths(this.active(), key === 'PageUp' ? -1 : 1);
    }
    const step = STEPS[key];
    return step === undefined ? null : addDays(this.active(), step);
  }

  private move(day: CalendarDay): void {
    this.active.set(day < this.min() ? this.min() : day > this.max() ? this.max() : day);
  }
}
