import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Logo } from '../../shared/ui/logo/logo';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';

/**
 * Termos de Uso e Política de Privacidade, em versão provisória, marcada como "versão de teste".
 * Os textos finais só entram depois de revisão por advogado (pendência do projeto); até lá, esta página
 * não afirma nada sobre dados nem sobre regras.
 */
@Component({
  selector: 'zf-legal-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Logo, Button, RouterLink, ThemeToggle],
  host: { class: 'block' },
  template: `
    <main class="mx-auto flex min-h-dvh max-w-[640px] flex-col gap-5 px-5 py-8">
      <div class="flex items-center justify-between">
        <a routerLink="/" aria-label="Zelafy, voltar ao início" class="inline-flex">
          <zf-logo style="--zf-logo-ring: var(--zf-page)" />
        </a>
        <zf-theme-toggle />
      </div>
      <span
        class="bg-verified text-on-verified inline-flex h-8 items-center self-start rounded-full px-3 text-[13px] font-bold"
      >
        Versão de teste
      </span>
      <h1 class="m-0 text-[27px] leading-[1.15] md:text-[30px] md:leading-[1.12]">{{ title }}</h1>
      <p class="text-ink-muted m-0 text-[15px] leading-normal">
        Este texto é provisório e existe só para testes do Zelafy. A versão final será publicada
        antes do lançamento.
      </p>
      <a zfButton="outline" routerLink="/" class="self-start">Voltar ao início</a>
    </main>
  `,
})
export class LegalPage {
  protected readonly title = String(inject(ActivatedRoute).snapshot.data['title']);
}
