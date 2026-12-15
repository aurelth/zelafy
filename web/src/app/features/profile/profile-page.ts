import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { isProfessional, roleLabels } from '../../core/auth/roles';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TabBar } from '../../shared/ui/tab-bar/tab-bar';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';
import { initials } from '../../shared/util/person';
import { SUPPORT_MAILTO } from '../../shared/util/support';

/**
 * O perfil (desenho aprovado em 2026-12-15): quem entrou, o papel, "Editar perfil", o convite "Quer atender pelo
 * Zelafy?" (só para quem ainda não é profissional), os textos legais, o suporte e "Sair".
 *
 * Se a consulta de quem entrou falhou (a sessão vale, mas o nome não veio), a página tenta de novo ao abrir e,
 * enquanto isso, mostra "Sua conta" sem o celular, sem "Editar perfil" e sem o convite.
 *
 * "Quero atender" leva a "Em breve" até o cadastro do profissional ficar pronto (Etapa 2 do Mapa do MVP).
 */
@Component({
  selector: 'zf-profile-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    Icon,
    NgTemplateOutlet,
    RouterLink,
    SiteFooter,
    SiteHeader,
    TabBar,
    ThemeToggle,
  ],
  host: {
    class: 'flex min-h-dvh flex-col pb-[calc(76px+env(safe-area-inset-bottom)+24px)] md:pb-0',
  },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[640px] flex-1 flex-col gap-4 px-5 pt-5 md:gap-5 md:px-6 md:pt-12 md:pb-16"
    >
      <div class="flex items-center justify-between pb-0.5 md:pb-0">
        <h1 class="m-0 text-[27px] leading-[1.15] md:text-4xl md:leading-[1.1]">Perfil</h1>
        <zf-theme-toggle class="md:hidden" />
      </div>

      <section
        aria-label="Seus dados"
        class="border-line bg-surface flex items-center gap-4 rounded-[18px] border p-4 md:p-5"
      >
        <div
          class="bg-surface-soft text-ink flex size-16 flex-none items-center justify-center rounded-full text-[22px] font-bold md:size-[72px] md:text-2xl"
        >
          @if (letters(); as text) {
            {{ text }}
          } @else {
            <zf-icon name="user" [size]="28" [strokeWidth]="1.8" />
          }
        </div>
        <div class="flex min-w-0 flex-1 flex-col gap-1">
          <span class="text-[19px] font-extrabold tracking-[-0.02em] md:text-[22px]">
            {{ auth.user()?.name ?? 'Sua conta' }}
          </span>
          @if (auth.user(); as user) {
            <span class="text-ink-muted text-sm leading-[normal]">{{ user.maskedPhone }}</span>
            <ul class="m-0 mt-0.5 flex list-none flex-wrap gap-1.5 p-0">
              @for (role of roles(); track role) {
                <li
                  class="bg-chip text-on-chip flex h-[26px] items-center rounded-[13px] px-2.5 text-xs font-bold"
                >
                  {{ role }}
                </li>
              }
            </ul>
          } @else {
            <span class="text-ink-muted text-sm">Não deu para carregar seus dados agora.</span>
          }
        </div>
        @if (auth.user()) {
          <div class="hidden md:block">
            <ng-container [ngTemplateOutlet]="editLink" />
          </div>
        }
      </section>

      @if (auth.user()) {
        <div class="md:hidden">
          <ng-container [ngTemplateOutlet]="editLink" />
        </div>
      }

      @if (invitesToOffer()) {
        <section
          aria-labelledby="offer-title"
          class="border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-4 md:p-5"
        >
          <div class="flex items-start gap-3.5">
            <span
              class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-xl"
            >
              <zf-icon name="toolbox" [size]="22" />
            </span>
            <div class="flex flex-col gap-1">
              <h2
                id="offer-title"
                class="m-0 text-lg leading-[normal] font-extrabold tracking-[-0.02em]"
              >
                Quer atender pelo Zelafy?
              </h2>
              <p class="text-ink-muted m-0 text-sm leading-normal">
                Receba pedidos de clientes perto de você. Você continua podendo pedir serviços com a
                mesma conta.
              </p>
            </div>
          </div>
          <a zfButton routerLink="/em-breve" class="h-[52px] rounded-[14px] font-extrabold">
            Quero atender
          </a>
        </section>
      }

      <nav
        aria-label="Informações"
        class="border-line bg-surface flex flex-col overflow-hidden rounded-[18px] border"
      >
        <a routerLink="/termos-de-uso" [class]="row">
          Termos de Uso
          <zf-icon name="chevron-right" class="text-ink-muted" />
        </a>
        <a routerLink="/politica-de-privacidade" [class]="dividedRow">
          Política de Privacidade
          <zf-icon name="chevron-right" class="text-ink-muted" />
        </a>
        <a [href]="support" [class]="dividedRow">
          Fale com o suporte
          <zf-icon name="chevron-right" class="text-ink-muted" />
        </a>
      </nav>

      <button
        zfButton="outline"
        type="button"
        class="h-[54px] w-full gap-2.5 rounded-[14px] text-base md:h-[52px] md:w-auto md:self-start md:px-6"
        (click)="auth.signOut()"
      >
        <zf-icon name="logout" [strokeWidth]="1.8" />
        Sair
      </button>
    </main>
    <zf-site-footer />
    <zf-tab-bar active="perfil" />

    <ng-template #editLink>
      <a
        zfButton="outline"
        routerLink="/perfil/editar"
        class="h-[52px] w-full gap-2.5 rounded-[14px] text-base md:h-11 md:w-auto md:px-7"
      >
        <zf-icon name="pencil" [size]="18" />
        Editar perfil
      </a>
    </ng-template>
  `,
})
export class ProfilePage {
  protected readonly auth = inject(AuthStore);

  protected readonly support = SUPPORT_MAILTO;
  protected readonly row =
    'hover:bg-surface-soft flex h-14 items-center justify-between px-4 text-[15px] font-semibold';
  protected readonly dividedRow = `${this.row} border-line border-t`;

  protected readonly letters = computed(() => initials(this.auth.user()?.name));
  protected readonly roles = computed(() => roleLabels(this.auth.user()?.roles));
  /** O convite só vale para quem já sabemos quem é e ainda não atende. */
  protected readonly invitesToOffer = computed(() => {
    const user = this.auth.user();
    return user !== null && !isProfessional(user.roles);
  });

  constructor() {
    if (!this.auth.user()) {
      void this.auth.loadUser();
    }
  }
}
