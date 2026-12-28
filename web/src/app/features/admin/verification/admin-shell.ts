import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../../shared/ui/icon/icon';
import { LogoLink } from '../../../shared/ui/logo-link/logo-link';
import { PanelBadge, PanelSection, PanelShell } from '../../../shared/ui/panel-shell/panel-shell';
import { AdminWho } from './verification-parts';

/** As telas do painel que já existem. */
export type AdminPlace = 'verification' | 'services';

const SOON = '/em-breve';

const SERVICES_PAGE = '/admin/servicos';

/** O menu do computador, na ordem dos quadros aprovados. O que ainda não existe leva ao "Em breve". */
const SIDE: readonly PanelSection[] = [
  { label: 'Visão geral', icon: 'grid', link: SOON },
  { label: 'Verificação', icon: 'shield', link: '/admin', place: 'verification' },
  { label: 'Pedidos', icon: 'orders', link: SOON },
  { label: 'Pagamentos', icon: 'pay', link: SOON },
  { label: 'Disputas', icon: 'warning', link: SOON },
  { label: 'Serviços', icon: 'layers', link: SERVICES_PAGE, place: 'services' },
];

/** A barra de baixo do celular: cinco lugares, como nos quadros. "Mais" guarda o que não cabe nela: hoje, só os Serviços. */
const BOTTOM: readonly PanelSection[] = [
  { label: 'Visão geral', icon: 'grid', link: SOON },
  { label: 'Verificação', icon: 'shield', link: '/admin', place: 'verification' },
  { label: 'Pedidos', icon: 'orders', link: SOON },
  { label: 'Disputas', icon: 'warning', link: SOON },
  { label: 'Mais', icon: 'menu', link: SERVICES_PAGE, place: 'services' },
];

/**
 * A moldura do painel administrativo (quadros aprovados em 2026-12-17): o menu dele em volta de cada tela. O número amarelo
 * é o de cadastros esperando conferência (o único número real; os outros do desenho eram exemplos).
 */
@Component({
  selector: 'zf-admin-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AdminWho, Icon, LogoLink, PanelShell],
  host: { class: 'block' },
  template: `
    <zf-panel-shell
      menuLabel="Menu do painel administrativo"
      barLabel="Navegação do painel"
      [side]="side"
      [bottom]="bottom"
      [place]="place()"
      [badge]="badge()"
      [topBar]="topBar()"
    >
      <button
        panelFoot
        type="button"
        class="border-on-panel-line text-on-panel mt-auto flex h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border text-sm font-semibold"
        (click)="signOut.emit()"
      >
        <zf-icon name="logout" [size]="18" [strokeWidth]="1.8" />
        Sair
      </button>
      @if (topBar()) {
        <header panelTop class="flex items-center justify-between gap-2.5 px-5 pt-5 md:hidden">
          <zf-logo-link />
          <zf-admin-who [compact]="true" />
        </header>
      }
      <ng-content />
    </zf-panel-shell>
  `,
})
export class AdminShell {
  /** Quantos cadastros esperam conferência (nulo ou zero: sem número). */
  readonly inReview = input<number | null>(null);
  /** A barra de cima do celular (logo e círculo). O cadastro aberto, nos quadros aprovados, começa direto na seta de voltar. */
  readonly topBar = input(true);

  /** A tela aberta, marcada no menu. */
  readonly place = input<AdminPlace>('verification');

  readonly signOut = output();

  protected readonly badge = computed<PanelBadge | null>(() => {
    const count = this.inReview();
    return count ? { place: 'verification', count, label: 'Esperando conferência' } : null;
  });
  protected readonly side = SIDE;
  protected readonly bottom = BOTTOM;
}
