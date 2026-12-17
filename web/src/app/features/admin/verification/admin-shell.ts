import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon, IconName } from '../../../shared/ui/icon/icon';
import { Logo } from '../../../shared/ui/logo/logo';
import { AdminWho } from './verification-parts';

interface Section {
  readonly label: string;
  readonly icon: IconName;
  readonly link: string;
  /** A única tela que existe hoje: as outras levam ao "Em breve". */
  readonly current?: true;
}

const SOON = '/em-breve';

/** O menu do computador, na ordem dos quadros aprovados. Só a Verificação existe; o resto leva ao "Em breve". */
const SIDE: readonly Section[] = [
  { label: 'Visão geral', icon: 'grid', link: SOON },
  { label: 'Verificação', icon: 'shield', link: '/admin', current: true },
  { label: 'Pedidos', icon: 'orders', link: SOON },
  { label: 'Pagamentos', icon: 'pay', link: SOON },
  { label: 'Disputas', icon: 'warning', link: SOON },
  { label: 'Serviços', icon: 'layers', link: SOON },
];

/** A barra de baixo do celular: cinco lugares, como nos quadros. "Mais" guarda o que não cabe nela. */
const BOTTOM: readonly Section[] = [
  { label: 'Visão geral', icon: 'grid', link: SOON },
  { label: 'Verificação', icon: 'shield', link: '/admin', current: true },
  { label: 'Pedidos', icon: 'orders', link: SOON },
  { label: 'Disputas', icon: 'warning', link: SOON },
  { label: 'Mais', icon: 'menu', link: SOON },
];

/**
 * A moldura do painel administrativo (quadros aprovados em 2026-12-17): menu escuro na lateral no computador; no
 * celular, a barra de cima com o logo e a de baixo com cinco lugares. O número amarelo do menu é o de cadastros
 * esperando conferência (o único número real; os outros do desenho eram exemplos).
 */
@Component({
  selector: 'zf-admin-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Logo, RouterLink, AdminWho],
  host: { class: 'bg-page text-ink flex min-h-dvh flex-col md:flex-row md:items-stretch' },
  template: `
    <aside
      aria-label="Menu do painel administrativo"
      class="bg-panel hidden flex-none flex-col gap-7 px-4 py-6 text-white md:sticky md:top-0 md:flex md:h-dvh md:w-[250px]"
    >
      <a routerLink="/admin" aria-label="Zelafy" class="px-2">
        <zf-logo style="--zf-text: #ffffff; --zf-logo-ring: var(--zf-panel)" />
      </a>
      <nav aria-label="Seções" class="flex flex-col gap-1.5">
        @for (section of side; track section.label) {
          <a
            [routerLink]="section.link"
            class="flex h-12 items-center gap-3 rounded-xl px-3.5 text-[15px]"
            [class]="
              section.current
                ? 'bg-panel-active font-bold text-white'
                : 'text-on-panel font-semibold'
            "
            [attr.aria-current]="section.current ? 'page' : null"
          >
            <zf-icon [name]="section.icon" />
            {{ section.label }}
            @if (section.current && inReview()) {
              <span
                class="bg-accent text-on-accent ml-auto flex h-[22px] min-w-[22px] items-center justify-center rounded-[11px] px-[7px] text-xs font-extrabold"
                ><span class="sr-only">Esperando conferência: </span>{{ inReview() }}</span
              >
            }
          </a>
        }
      </nav>
      <button
        type="button"
        class="border-on-panel-line text-on-panel mt-auto flex h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border text-sm font-semibold"
        (click)="signOut.emit()"
      >
        <zf-icon name="logout" [size]="18" [strokeWidth]="1.8" />
        Sair
      </button>
    </aside>

    <div class="flex min-w-0 flex-1 flex-col">
      @if (topBar()) {
        <header class="flex items-center justify-between gap-2.5 px-5 pt-5 md:hidden">
          <a routerLink="/admin" aria-label="Zelafy"><zf-logo /></a>
          <zf-admin-who [initials]="initials()" [compact]="true" />
        </header>
      }
      <main
        class="flex flex-1 flex-col gap-4 px-5 pt-4 pb-[calc(96px+env(safe-area-inset-bottom))] md:gap-6 md:p-8"
        [class]="topBar() ? '' : 'max-md:pt-5'"
      >
        <ng-content />
      </main>
    </div>

    <nav
      aria-label="Navegação do painel"
      class="border-line bg-surface fixed inset-x-0 bottom-0 z-10 grid h-[calc(76px+env(safe-area-inset-bottom))] grid-cols-5 border-t pb-[env(safe-area-inset-bottom)] md:hidden"
    >
      @for (section of bottom; track section.label) {
        <a
          [routerLink]="section.link"
          class="flex flex-col items-center justify-center gap-1 text-[11px]"
          [class]="section.current ? 'text-link font-bold' : 'text-ink-muted font-semibold'"
          [attr.aria-current]="section.current ? 'page' : null"
        >
          <span class="relative flex">
            <zf-icon [name]="section.icon" [size]="22" />
            @if (section.current && inReview()) {
              <span
                class="bg-accent text-on-accent absolute -top-1.5 left-1/2 ml-1 flex h-[18px] min-w-[18px] items-center justify-center rounded-[9px] px-[5px] text-[11px] font-extrabold"
                ><span class="sr-only">Esperando conferência: </span>{{ inReview() }}</span
              >
            }
          </span>
          {{ section.label }}
        </a>
      }
    </nav>
  `,
})
export class AdminShell {
  /** Quantos cadastros esperam conferência (nulo ou zero: sem número). */
  readonly inReview = input<number | null>(null);
  /** As iniciais de quem entrou, para o círculo do alto. */
  readonly initials = input('');
  /** A barra de cima do celular (logo e círculo). O cadastro aberto, nos quadros aprovados, começa direto na seta de voltar. */
  readonly topBar = input(true);

  readonly signOut = output();

  protected readonly side = SIDE;
  protected readonly bottom = BOTTOM;
}
