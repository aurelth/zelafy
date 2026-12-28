import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  model,
  signal,
  viewChild,
} from '@angular/core';
import { CalendarDay, addDays, dayOf, sayDay, sayDayInFull } from '../../util/calendar-day';
import { WIDE_QUERY, mediaQuery } from '../../util/media-query';
import { Calendar } from '../calendar/calendar';
import { Icon } from '../icon/icon';
import { Overlay } from '../overlay/overlay';

let nextId = 0;

/**
 * O campo de escolher um dia, de hoje até `daysAhead` dias (desenho aprovado em 2026-12-28): o calendário é um painel embaixo
 * do campo na web e uma folha no celular; fecha ao escolher, com Esc e ao tocar fora.
 */
@Component({
  selector: 'zf-day-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Calendar, Icon, Overlay],
  host: {
    class: 'block',
    '(document:click)': 'closeOnOutsideClick($event)',
    '(keydown.escape)': 'escape($event)',
  },
  template: `
    <div #anchor class="flex flex-col gap-1.5">
      <span [id]="labelId" class="text-ink-muted text-xs font-bold">{{ label() }}</span>
      <button
        #field
        type="button"
        [id]="id"
        aria-haspopup="dialog"
        [attr.aria-labelledby]="labelId + ' ' + id"
        class="bg-surface box-border flex h-[60px] w-full cursor-pointer items-center justify-between rounded-[14px] border-[1.5px] px-4 text-[17px] font-semibold"
        [class]="
          (describedBy() ? 'border-danger ' : 'border-field-line ') +
          (value() ? 'text-ink' : 'text-ink-muted')
        "
        [attr.aria-expanded]="open()"
        [attr.aria-describedby]="describedBy()"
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
            [value]="value()"
            [min]="today"
            [max]="last()"
            [today]="today"
            (picked)="pick($event)"
          />
        </div>
      }
    </div>
    @if (open() && !wide()) {
      <zf-overlay [labelledBy]="titleId" (dismissed)="open.set(false)">
        <div class="flex items-center justify-between gap-3">
          <div class="flex flex-col gap-0.5">
            <h2 [id]="titleId" class="m-0 text-xl leading-[1.2] tracking-[-0.02em]">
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
          [value]="value()"
          [min]="today"
          [max]="last()"
          [today]="today"
          (picked)="pick($event)"
        />
      </zf-overlay>
    }
  `,
})
export class DayField {
  protected readonly id = `zf-day-${nextId++}`;
  protected readonly labelId = `${this.id}-label`;
  protected readonly titleId = `${this.id}-title`;
  private readonly injector = inject(Injector);
  private readonly anchor = viewChild<ElementRef<HTMLElement>>('anchor');
  private readonly field = viewChild<ElementRef<HTMLButtonElement>>('field');
  private readonly calendar = viewChild(Calendar);

  readonly label = input.required<string>();
  readonly value = model<CalendarDay | null>(null);
  readonly daysAhead = input.required<number>();
  /** O id do aviso de erro, enquanto há um: a borda fica vermelha e o leitor de tela o liga ao campo. */
  readonly describedBy = input<string | null>(null);

  protected readonly today = dayOf(new Date());
  protected readonly last = computed(() => addDays(this.today, this.daysAhead()));
  protected readonly todayText = `Hoje é ${sayDayInFull(this.today)}.`;
  protected readonly wide = mediaQuery(WIDE_QUERY);
  protected readonly open = signal(false);
  protected readonly dateText = computed(() => {
    const date = this.value();
    return date === null ? 'Escolha a data' : sayDay(date);
  });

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
    this.value.set(day);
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
