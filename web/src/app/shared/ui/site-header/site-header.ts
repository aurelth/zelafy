import { ChangeDetectionStrategy, Component, booleanAttribute, inject, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthStore } from '../../../core/auth/auth.store';
import { Button } from '../button/button';
import { LogoLink } from '../logo-link/logo-link';
import { ThemeToggle } from '../theme-toggle/theme-toggle';
import { UserMenu } from '../user-menu/user-menu';

/**
 * O cabeçalho da web (a partir de 768 px; no celular cada tela tem o seu topo): logo, os atalhos, o botão de
 * tema e a conta. Os dois atalhos do meio são da Home ("Orçamentos" e "Garantia"); para quem entrou, o lugar deles é de
 * "Pedir orçamentos" e "Meus pedidos" (desenhos aprovados em 2026-12-28). Quem não entrou vê "Entrar" e "Criar conta" (os dois levam à
 * mesma tela, a de entrar ou criar conta); quem entrou, o menu da conta. Enquanto a sessão é lida, a área da conta fica
 * vazia.
 *
 * Entre 768 e 1023 px, os quatro atalhos e o nome da pessoa não cabem na linha: o botão da conta fica só com a foto e
 * "Para profissionais" sai (quem quer atender também chega pelo Perfil).
 *
 * O atalho da página aberta ("Como funciona", "Para profissionais") fica sublinhado.
 * `minimal` deixa só o logo e o botão de tema (a página "Em breve").
 */
@Component({
  selector: 'zf-site-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LogoLink, RouterLink, RouterLinkActive, Button, ThemeToggle, UserMenu],
  host: { class: 'hidden md:block' },
  template: `
    <header class="border-line bg-surface relative z-10 border-b">
      <div
        class="mx-auto flex max-w-[1228px] flex-wrap items-center justify-between gap-4 px-6 py-4"
      >
        <zf-logo-link />
        @if (!minimal()) {
          <nav
            aria-label="Principal"
            class="text-ink-muted flex flex-wrap gap-x-5 gap-y-2 text-[15px] font-semibold lg:gap-x-7"
          >
            <a
              routerLink="/como-funciona"
              routerLinkActive="text-ink border-brand border-b-2 pb-1"
              ariaCurrentWhenActive="page"
              class="hover:text-ink"
            >
              Como funciona
            </a>
            @if (auth.status() === 'authenticated') {
              <a
                routerLink="/pedir"
                routerLinkActive="text-ink border-brand border-b-2 pb-1"
                ariaCurrentWhenActive="page"
                class="hover:text-ink"
              >
                Pedir orçamentos
              </a>
              <a
                routerLink="/meus-pedidos"
                routerLinkActive="text-ink border-brand border-b-2 pb-1"
                ariaCurrentWhenActive="page"
                class="hover:text-ink"
              >
                Meus pedidos
              </a>
            } @else {
              <a routerLink="/" fragment="orcamentos" class="hover:text-ink">Orçamentos</a>
              <a routerLink="/" fragment="garantia" class="hover:text-ink">Garantia</a>
            }
            <a
              routerLink="/para-profissionais"
              routerLinkActive="text-ink border-brand border-b-2 pb-1"
              ariaCurrentWhenActive="page"
              class="hover:text-ink"
              [class.max-lg:hidden]="auth.status() === 'authenticated'"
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
