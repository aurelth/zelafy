import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Enquanto a Home mostra profissionais, preços e avaliações de exemplo, o rodapé diz isso. Sai junto com
 * os dados de exemplo (pendência "Antes do Production").
 */
export const EXAMPLE_NOTICE = 'Dados de exemplo: nomes, preços e avaliações são fictícios.';

/** O rodapé da web (a partir de 768 px): o nome e o aviso de que os dados da tela são de exemplo. */
@Component({
  selector: 'zf-site-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'hidden md:block' },
  template: `
    <footer class="border-line bg-surface border-t">
      <div
        class="text-ink-muted mx-auto flex max-w-[1180px] flex-wrap justify-between gap-3 px-6 py-7 text-sm"
      >
        <span class="text-ink text-lg font-extrabold tracking-[-0.03em]">zelafy</span>
        <span>{{ notice }}</span>
      </div>
    </footer>
  `,
})
export class SiteFooter {
  protected readonly notice = EXAMPLE_NOTICE;
}
