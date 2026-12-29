import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon, IconName } from '../../shared/ui/icon/icon';

/** Uma linha das listas de pedidos, propostas e serviços: a etiqueta de estado (o conteúdo), o serviço, onde e quando, e o valor (no celular, embaixo). */
@Component({
  selector: 'zf-list-row',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, RouterLink],
  host: { class: 'block' },
  template: `
    <a
      [routerLink]="link()"
      class="border-line bg-surface text-ink flex items-start gap-3.5 rounded-[18px] border p-[18px]"
    >
      <span
        class="bg-surface-soft flex size-11 flex-none items-center justify-center rounded-xl"
        [class]="ended() ? 'text-ink-muted' : 'text-link'"
      >
        <zf-icon [name]="icon()" [size]="22" />
      </span>
      <span class="flex min-w-0 flex-1 flex-col gap-1.5">
        <ng-content />
        <span class="text-[17px] leading-[1.3] font-extrabold tracking-[-0.02em] break-words">{{
          title()
        }}</span>
        <span class="text-ink-muted text-sm leading-[1.45]">{{ place() }}<br />{{ detail() }}</span>
        @if (value(); as text) {
          <span class="text-[17px] font-extrabold tracking-[-0.02em] md:hidden">{{ text }}</span>
        }
      </span>
      <span class="flex items-center gap-2 self-center">
        @if (value(); as text) {
          <span
            class="hidden text-[17px] font-extrabold tracking-[-0.02em] whitespace-nowrap md:inline"
            >{{ text }}</span
          >
        }
        <zf-icon name="chevron-right" class="text-ink-muted" />
      </span>
    </a>
  `,
})
export class ListRow {
  readonly link = input.required<string | readonly string[]>();
  readonly icon = input.required<IconName>();
  readonly title = input.required<string>();
  readonly place = input.required<string>();
  readonly detail = input.required<string>();
  readonly value = input<string | null>(null);
  /** O que acabou fica com o ícone apagado. */
  readonly ended = input(false);
}
