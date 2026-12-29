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
  // Os ícones a mais para as categorias que o Admin criar (aprovados em 2026-12-26); a casa é o `residence` e o cadeado, o `lock`.
  leaf: ['M20 4c-9 0-14 4-14 10a6 6 0 0 0 6 6c6 0 8-6 8-16z', 'M4 21c2-5 5-8 10-11'],
  truck: [
    'M2 6h12v10H2z',
    'M14 10h4l3 3v3h-7z',
    'M7 16a2 2 0 1 0 0 4 2 2 0 0 0 0-4z',
    'M17 16a2 2 0 1 0 0 4 2 2 0 0 0 0-4z',
  ],
  bricks: [
    'M3 5h18v14H3z',
    'M3 9.7h18M3 14.3h18',
    'M9 5v4.7M15 5v4.7M12 9.7v4.6M9 14.3V19M15 14.3V19',
  ],
  window: ['M4 4h16v16H4z', 'M12 4v16M4 12h16'],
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
  // O painel administrativo e a conferência dos documentos (aprovados em 2026-12-17, quadros "Verificação do Admin"): o menu,
  // a lista dos documentos, "Ampliar" e "Atualizar a fila". `warning` é o triângulo de "Disputas", outro desenho que o `alert` redondo.
  grid: [
    'M5.5 4h3.5a1.5 1.5 0 0 1 1.5 1.5V9A1.5 1.5 0 0 1 9 10.5H5.5A1.5 1.5 0 0 1 4 9V5.5A1.5 1.5 0 0 1 5.5 4z',
    'M15 4h3.5A1.5 1.5 0 0 1 20 5.5V9a1.5 1.5 0 0 1-1.5 1.5H15A1.5 1.5 0 0 1 13.5 9V5.5A1.5 1.5 0 0 1 15 4z',
    'M5.5 13.5H9a1.5 1.5 0 0 1 1.5 1.5v3.5A1.5 1.5 0 0 1 9 20H5.5A1.5 1.5 0 0 1 4 18.5V15a1.5 1.5 0 0 1 1.5-1.5z',
    'M15 13.5h3.5A1.5 1.5 0 0 1 20 15v3.5a1.5 1.5 0 0 1-1.5 1.5H15a1.5 1.5 0 0 1-1.5-1.5V15A1.5 1.5 0 0 1 15 13.5z',
  ],
  pay: ['M3 6h18v12H3z', 'M3 10h18'],
  warning: ['M12 4l9 16H3z', 'M12 10v4', 'M12 17.2v.1'],
  layers: ['M12 3l9 5-9 5-9-5z', 'M3 13l9 5 9-5'],
  menu: ['M4 7h16M4 12h16M4 17h16'],
  // O campo da data do pedido (aprovado em 2026-12-28).
  calendar: ['M4 5.5h16V20H4z', 'M8 3v5M16 3v5M4 10.5h16'],
  // A foto de perfil (aprovada em 2026-12-26).
  camera: ['M4 8h3.5L9 5.5h6L16.5 8H20v11H4z', 'M12 10a3.2 3.2 0 1 0 0 6.4 3.2 3.2 0 0 0 0-6.4z'],
  // Contratar e pagar (aprovados em 2026-12-28).
  phone: [
    'M6 3.5h4l1.5 4.5-2.3 1.6a12 12 0 0 0 5.2 5.2l1.6-2.3 4.5 1.5v4a2 2 0 0 1-2.2 2A17 17 0 0 1 4 5.7a2 2 0 0 1 2-2.2z',
  ],
  copy: ['M8.5 8.5h11v11h-11z', 'M15.5 8.5v-4h-11v11h4'],
  pix: ['M12 3.5l8.5 8.5-8.5 8.5L3.5 12z', 'M8 12l4-4 4 4-4 4z'],
  // A janela de zoom das fotos (aprovada em 2026-12-26).
  plus: ['M12 5v14', 'M5 12h14'],
  minus: ['M5 12h14'],
  'id-front': [
    'M3 6h18v12H3z',
    'M9 9a2 2 0 1 0 0 4 2 2 0 0 0 0-4z',
    'M6 16c.4-1.5 1.6-2.2 3-2.2s2.6.7 3 2.2',
    'M15 10h3M15 13.5h3',
  ],
  'id-back': ['M3 6h18v12H3z', 'M3 10h18', 'M6.5 14h6M6.5 16.2h3.5'],
  selfie: [
    'M12 5.4a3.6 3.6 0 1 0 0 7.2 3.6 3.6 0 0 0 0-7.2z',
    'M4.5 20c.8-3.6 3.8-5.4 7.5-5.4s6.7 1.8 7.5 5.4',
  ],
  residence: ['M3 11l9-8 9 8', 'M5 10v10h14V10', 'M10 20v-5h4v5'],
  expand: ['M14 4h6v6', 'M10 20H4v-6', 'M20 4l-7 7', 'M4 20l7-7'],
  refresh: ['M20 11a8 8 0 1 0-2.3 5.7', 'M20 5v6h-6'],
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
