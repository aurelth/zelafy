import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Logo do Zelafy, conforme o protótipo aprovado: quadrado índigo com um "Z" em traço branco,
 * ponto amarelo no canto e o nome em minúsculas. A cor do anel do ponto acompanha o fundo
 * sobre o qual o logo está; troque --zf-logo-ring quando não for o cartão claro.
 */
@Component({
  selector: 'zf-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { role: 'img', 'aria-label': 'Zelafy' },
  template: `
    <span class="mark" aria-hidden="true">
      <svg
        class="z"
        viewBox="0 0 24 24"
        fill="none"
        stroke="#ffffff"
        stroke-width="2.6"
        stroke-linecap="round"
        stroke-linejoin="round"
        aria-hidden="true"
      >
        <path d="M6 6.5h12L6 17.5h12" />
      </svg>
      <span class="dot"></span>
    </span>
    <span class="wordmark" aria-hidden="true">zelafy</span>
  `,
  styleUrl: './logo.scss',
})
export class Logo {}
