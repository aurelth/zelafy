import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { PanelBadge, PanelSection, PanelShell } from '../../shared/ui/panel-shell/panel-shell';
import { PanelStore } from './panel.store';

/** A agenda e os recebimentos ainda não existem: "Em breve" até lá. */
const SECTIONS: readonly PanelSection[] = [
  { label: 'Pedidos', icon: 'orders', link: '/painel', place: 'orders' },
  { label: 'Agenda', icon: 'calendar', link: '/em-breve' },
  { label: 'Recebimentos', icon: 'pay', link: '/em-breve' },
  { label: 'Perfil', icon: 'user', link: '/perfil' },
];

/** A moldura do painel do profissional (desenho aprovado em 2026-12-28); o número amarelo é o de pedidos novos. */
@Component({
  selector: 'zf-professional-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PanelShell, RouterLink],
  host: { class: 'block' },
  template: `
    <zf-panel-shell
      menuLabel="Menu do profissional"
      barLabel="Navegação do painel"
      place="orders"
      [side]="sections"
      [bottom]="sections"
      [badge]="badge()"
      [topBar]="false"
    >
      <a
        panelFoot
        routerLink="/"
        class="border-on-panel-line text-on-panel mt-auto flex h-11 items-center justify-center rounded-xl border text-sm font-semibold"
        >Ver como cliente</a
      >
      <div class="mx-auto flex w-full max-w-[820px] flex-col gap-3.5 md:gap-5"><ng-content /></div>
    </zf-panel-shell>
  `,
})
export class ProfessionalShell {
  private readonly panel = inject(PanelStore);
  protected readonly sections = SECTIONS;
  protected readonly badge = computed<PanelBadge | null>(() => {
    const count = this.panel.newCount();
    return count ? { place: 'orders', count, label: 'Pedidos novos' } : null;
  });

  constructor() {
    const auth = inject(AuthStore);
    if (!auth.user()) {
      void auth.loadUser();
    }
  }
}
