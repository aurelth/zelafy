import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Os ícones do protótipo aprovado (viewBox 24, traço de 1,9, pontas arredondadas), como caminhos locais:
 * nada de fonte de ícones nem de pedido à rede. Ícone novo entra aqui depois de desenhado e aprovado.
 */
const CIRCLE = 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z';

const ICONS = {
  'arrow-left': ['M15 5l-7 7 7 7'],
  alert: [CIRCLE, 'M12 8v5', 'M12 16.5v.01'],
  'check-circle': [CIRCLE, 'M8.5 12.5l2.5 2.5 4.5-5'],
  check: ['M5.5 12.5l4.5 4.5 8.5-9.5'],
  'shield-check': ['M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z', 'M9 12l2 2 4-4'],
  lock: [
    'M8 11V8a4 4 0 0 1 8 0v3',
    'M5 13a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2z',
  ],
  document: ['M7 3h8l4 4v14H7z', 'M15 3v4h4', 'M10 13h6', 'M10 17h4'],
  // Lua e sol do botão de tema (aprovados em 2026-12-14): a lua é uma meia-lua cheia; o sol, um círculo com oito raios curtos.
  moon: ['M20.2 14.6A8.6 8.6 0 0 1 9.4 3.8a8.6 8.6 0 1 0 10.8 10.8z'],
  sun: [
    'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z',
    'M12 2.8v2',
    'M12 19.2v2',
    'M2.8 12h2',
    'M19.2 12h2',
    'M5.5 5.5l1.4 1.4',
    'M17.1 17.1l1.4 1.4',
    'M5.5 18.5l1.4-1.4',
    'M17.1 6.9l1.4-1.4',
  ],
} as const satisfies Record<string, readonly string[]>;

export type IconName = keyof typeof ICONS;

@Component({
  selector: 'zf-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true', class: 'inline-flex shrink-0' },
  template: `
    <svg
      [attr.width]="size()"
      [attr.height]="size()"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      [attr.stroke-width]="strokeWidth()"
      stroke-linecap="round"
      stroke-linejoin="round"
      focusable="false"
    >
      @for (d of paths(); track d) {
        <path [attr.d]="d" />
      }
    </svg>
  `,
})
export class Icon {
  readonly name = input.required<IconName>();
  readonly size = input(20);
  readonly strokeWidth = input(1.9);

  protected readonly paths = computed<readonly string[]>(() => ICONS[this.name()]);
}
