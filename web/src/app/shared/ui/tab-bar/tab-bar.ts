import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon, IconName } from '../icon/icon';

export type TabName = 'inicio' | 'perfil';

interface Tab {
  readonly id: TabName | 'pedidos' | 'mensagens';
  readonly label: string;
  readonly icon: IconName;
  readonly link: string;
}

/** Pedidos e Mensagens ainda não existem: levam à página "Em breve" (decidido com o Aurel em 2026-12-14). */
const TABS: readonly Tab[] = [
  { id: 'inicio', label: 'Início', icon: 'home', link: '/' },
  { id: 'pedidos', label: 'Pedidos', icon: 'orders', link: '/em-breve' },
  { id: 'mensagens', label: 'Mensagens', icon: 'messages', link: '/em-breve' },
  { id: 'perfil', label: 'Perfil', icon: 'user', link: '/perfil' },
];

/**
 * As quatro abas do celular, coladas no pé da tela (76 px mais a área segura do aparelho). Só para quem
 * entrou: quem não entrou não tem abas. `active` marca a aba da página aberta (em índigo, no escuro em
 * lilás, como todo texto de destaque).
 */
@Component({
  selector: 'zf-tab-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, RouterLink],
  host: { class: 'md:hidden' },
  template: `
    <nav
      aria-label="Navegação principal"
      class="border-line bg-surface fixed inset-x-0 bottom-0 z-10 grid h-[calc(76px+env(safe-area-inset-bottom))] grid-cols-4 border-t pb-[env(safe-area-inset-bottom)]"
    >
      @for (tab of tabs; track tab.id) {
        <a
          [routerLink]="tab.link"
          class="flex flex-col items-center justify-center gap-1 text-[11px]"
          [class]="tab.id === active() ? 'text-link font-bold' : 'text-ink-muted font-semibold'"
          [attr.aria-current]="tab.id === active() ? 'page' : null"
        >
          <zf-icon [name]="tab.icon" [size]="22" />
          {{ tab.label }}
        </a>
      }
    </nav>
  `,
})
export class TabBar {
  protected readonly tabs = TABS;

  readonly active = input.required<TabName>();
}
