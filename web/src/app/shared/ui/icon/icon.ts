import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Os ícones do protótipo aprovado (viewBox 24, traço de 1,9, pontas arredondadas), como caminhos locais:
 * nada de fonte de ícones nem de pedido à rede. Ícone novo entra aqui depois de desenhado e aprovado.
 */
const CIRCLE = 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z';

const ICONS = {
  'arrow-left': ['M15 5l-7 7 7 7'],
  'chevron-left': ['M15 6l-6 6 6 6'],
  pencil: ['M4 20h4L19 9l-4-4L4 16z', 'M13.5 6.5l4 4'],
  alert: [CIRCLE, 'M12 8v5', 'M12 16.5v.01'],
  'check-circle': [CIRCLE, 'M8.5 12.5l2.5 2.5 4.5-5'],
  check: ['M5.5 12.5l4.5 4.5 8.5-9.5'],
  'shield-check': ['M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z', 'M9 12l2 2 4-4'],
  lock: [
    'M8 11V8a4 4 0 0 1 8 0v3',
    'M5 13a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2z',
  ],
  document: ['M7 3h8l4 4v14H7z', 'M15 3v4h4', 'M10 13h6', 'M10 17h4'],
  'chevron-down': ['M6 9l6 6 6-6'],
  'chevron-up': ['M6 15l6-6 6 6'],
  'chevron-right': ['M9 6l6 6-6 6'],
  user: ['M12 4a4 4 0 1 0 0 8 4 4 0 0 0 0-8z', 'M4 21c0-4 4-6 8-6s8 2 8 6'],
  logout: ['M10 4H5v16h5', 'M15 8l4 4-4 4', 'M19 12H9'],
  bell: ['M6 17V11a6 6 0 0 1 12 0v6l1.5 2h-15z', 'M10 21h4'],
  search: ['M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14z', 'M20 20l-3.5-3.5'],
  // As quatro abas do celular (Início, Pedidos, Mensagens; o Perfil usa o "user").
  home: ['M3 11l9-8 9 8', 'M5 10v10h14V10'],
  orders: ['M5 4h14v17H5z', 'M9 9h6', 'M9 13h6', 'M9 17h4'],
  messages: ['M4 5h16v11H9l-5 4z'],
  // Os seis serviços da Home (aprovados em 2026-12-14).
  'air-conditioner': [
    'M3 5h18v8a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z',
    'M7 10h10',
    'M8 17v2',
    'M12 17v3',
    'M16 17v2',
  ],
  toolbox: [
    'M3 9h18v10H3z',
    'M9 9V7a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2',
    'M3 13.5h18',
    'M11 13.5v2h2v-2',
  ],
  cleaning: [
    'M5.5 10h12l-1.3 8.7a1.2 1.2 0 0 1-1.2 1H8a1.2 1.2 0 0 1-1.2-1z',
    'M7.5 10V9a4 4 0 0 1 8 0v1',
    'M19.5 2.5l.8 2 2 .8-2 .8-.8 2-.8-2-2-.8 2-.8z',
  ],
  bolt: ['M13 3L5 13h6l-1 8 8-10h-6z'],
  faucet: [
    'M8 3h6',
    'M11 3v4',
    'M4 7h12a3 3 0 0 1 3 3v1',
    'M17 11h4',
    'M19 14.5c1 1.3 1.6 2.2 1.6 3a1.6 1.6 0 0 1-3.2 0c0-.8.6-1.7 1.6-3z',
  ],
  'paint-roller': ['M5 4h11v5H5z', 'M16 6.5h3v5h-8v3', 'M10 14.5h2V21h-2z'],
  // Os ícones dos documentos e dos estados do Perfil do profissional (aprovados em 2026-12-15): enviar, relógio, foto,
  // fechar, pino e o escudo do selo "Documento verificado" (outro desenho que o "shield-check").
  upload: ['M12 16V5M7.5 9.5L12 5l4.5 4.5M5 19h14'],
  clock: [CIRCLE, 'M12 7v5l3 2'],
  image: [
    'M6.5 4.5h11a3 3 0 0 1 3 3v9a3 3 0 0 1-3 3h-11a3 3 0 0 1-3-3v-9a3 3 0 0 1 3-3z',
    'M9 8.4a1.6 1.6 0 1 0 0 3.2 1.6 1.6 0 0 0 0-3.2z',
    'M4 17l5-4.5 3.5 3L15 13l5 4.5',
  ],
  x: ['M6 6l12 12', 'M18 6L6 18'],
  pin: [
    'M12 21s-6.5-5.6-6.5-11a6.5 6.5 0 0 1 13 0c0 5.4-6.5 11-6.5 11z',
    'M12 7.6a2.4 2.4 0 1 0 0 4.8 2.4 2.4 0 0 0 0-4.8z',
  ],
  shield: ['M12 3l7 3v5c0 4.5-3 8-7 10-4-2-7-5.5-7-10V6z', 'M9 12l2 2 4-4'],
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
