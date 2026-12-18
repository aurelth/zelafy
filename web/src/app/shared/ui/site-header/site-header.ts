import { ChangeDetectionStrategy, Component, booleanAttribute, inject, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthStore } from '../../../core/auth/auth.store';
import { Button } from '../button/button';
import { Logo } from '../logo/logo';
import { ThemeToggle } from '../theme-toggle/theme-toggle';
import { UserMenu } from '../user-menu/user-menu';

/**
 * O cabeçalho da web (a partir de 768 px; no celular cada tela tem o seu topo): logo, os quatro atalhos, o
 * botão de tema e a conta. Quem não entrou vê "Entrar" e "Criar conta" (os dois levam à mesma tela, a de
 * entrar ou criar conta); quem entrou, o menu da conta. Enquanto a sessão é lida, a área da conta fica vazia.
 *
 * O atalho da página aberta ("Como funciona", "Para profissionais") fica sublinhado.
 * `minimal` deixa só o logo e o botão de tema (a página "Em breve").
 */
@Component({
  selector: 'zf-site-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Logo, RouterLink, RouterLinkActive, Button, ThemeToggle, UserMenu],
  host: { class: 'hidden md:block' },
  template: `
    <header class="border-line bg-surface relative z-10 border-b">
      <div
        class="mx-auto flex max-w-[1228px] flex-wrap items-center justify-between gap-4 px-6 py-4"
      >
        <a routerLink="/" aria-label="Zelafy, voltar ao início" class="inline-flex">
          <zf-logo />
        </a>
        @if (!minimal()) {
          <nav
            aria-label="Principal"
            class="text-ink-muted flex flex-wrap gap-x-7 gap-y-2 text-[15px] font-semibold"
          >
            <a
              routerLink="/como-funciona"
              routerLinkActive="text-ink border-brand border-b-2 pb-1"
              ariaCurrentWhenActive="page"
              class="hover:text-ink"
            >
              Como funciona
            </a>
            <a routerLink="/" fragment="orcamentos" class="hover:text-ink">Orçamentos</a>
            <a routerLink="/" fragment="garantia" class="hover:text-ink">Garantia</a>
            <a
              routerLink="/para-profissionais"
              routerLinkActive="text-ink border-brand border-b-2 pb-1"
              ariaCurrentWhenActive="page"
              class="hover:text-ink"
            >
              Para profissionais
            </a>
          </nav>
        }
        <div class="flex items-start gap-2.5">
          <zf-theme-toggle />
          @if (!minimal()) {
            @if (auth.status() === 'authenticated') {
              <zf-user-menu />
            } @else if (auth.status() === 'anonymous') {
              <a zfButton="outline" routerLink="/entrar">Entrar</a>
              <a zfButton="compact" routerLink="/entrar">Criar conta</a>
            }
          }
        </div>
      </div>
    </header>
  `,
})
export class SiteHeader {
  protected readonly auth = inject(AuthStore);

  /** `<zf-site-header minimal />`: o atributo sem valor também liga. */
  readonly minimal = input(false, { transform: booleanAttribute });
}
