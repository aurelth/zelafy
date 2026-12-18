import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../icon/icon';

export interface FaqItem {
  readonly question: string;
  readonly answer: string;
}

/**
 * As perguntas frequentes das páginas "Como funciona" e "Para profissionais" (desenhos aprovados em 2026-12-12
 * e 2026-12-18): cada pergunta abre e fecha, com o teclado e o leitor de tela do próprio navegador, porque é
 * um `<details>`. A primeira vem aberta, para a lista não parecer só uma coluna de títulos (`openFirst` falso
 * deixa tudo fechado, para a segunda coluna de uma lista dividida em duas).
 */
@Component({
  selector: 'zf-faq-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: { class: 'flex flex-col gap-2.5' },
  template: `
    @for (item of items(); track item.question; let first = $first) {
      <details
        class="group border-line bg-surface rounded-[14px] border"
        [open]="first && openFirst()"
      >
        <summary
          class="flex min-h-11 cursor-pointer list-none items-center justify-between gap-3 px-[18px] py-3.5 text-[15px] leading-[1.3] font-bold [&::-webkit-details-marker]:hidden"
        >
          {{ item.question }}
          <zf-icon
            name="chevron-down"
            class="text-link transition-transform group-open:rotate-180"
            [size]="18"
          />
        </summary>
        <p class="text-ink-muted m-0 px-[18px] pb-4 text-[15px] leading-[1.55]">
          {{ item.answer }}
        </p>
      </details>
    }
  `,
})
export class FaqList {
  readonly items = input.required<readonly FaqItem[]>();
  readonly openFirst = input(true);
}
