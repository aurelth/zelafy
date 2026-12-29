import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthStore } from '../../core/auth/auth.store';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TabBar } from '../../shared/ui/tab-bar/tab-bar';

/** A moldura das páginas de "Meus pedidos": o cabeçalho, a coluna do conteúdo, o rodapé e a barra do celular. */
@Component({
  selector: 'zf-client-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SiteFooter, SiteHeader, TabBar],
  host: {
    class: 'flex min-h-dvh flex-col pb-[calc(76px+env(safe-area-inset-bottom)+24px)] md:pb-0',
  },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[768px] flex-1 flex-col gap-3.5 px-5 pt-3 md:gap-5 md:px-6 md:pt-10 md:pb-16"
    >
      <ng-content />
    </main>
    <zf-site-footer />
    <zf-tab-bar active="pedidos" />
  `,
})
export class ClientPage {
  constructor() {
    const auth = inject(AuthStore);
    if (!auth.user()) {
      void auth.loadUser();
    }
  }
}
