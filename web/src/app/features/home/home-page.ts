import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthStore } from '../../core/auth/auth.store';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TabBar } from '../../shared/ui/tab-bar/tab-bar';
import { HomeMobile } from './home-mobile';
import { HomeWeb } from './home-web';
import { RequestDesk } from './request-desk';
import { RequestWindow } from './request-window';

/**
 * A Home (desenho aprovado em 2026-12-14), a mesma rota para quem entrou e para quem não entrou: a diferença
 * está na conta do cabeçalho (menu da conta ou "Entrar") e nas abas do celular, que só quem entrou tem.
 *
 * Uma rota só, responsiva: a partir de 768 px vale a versão da web; abaixo, a do celular. O rodapé daqui, com o
 * nome e os Termos e a Política, é o da web; o do celular fica dentro da própria Home do celular (só para quem
 * não entrou, porque quem entrou tem as abas). O começo do pedido (`RequestDesk`) é um só para as duas versões.
 */
@Component({
  selector: 'zf-home-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SiteHeader, SiteFooter, HomeWeb, HomeMobile, RequestWindow, TabBar],
  providers: [RequestDesk],
  host: { '[class]': 'hostClass()' },
  template: `
    <zf-site-header />
    <main>
      <zf-home-mobile />
      <zf-home-web />
    </main>
    <zf-site-footer links webOnly />
    <zf-request-window />
    @if (member()) {
      <zf-tab-bar active="inicio" />
    }
  `,
})
export class HomePage {
  private readonly auth = inject(AuthStore);

  constructor() {
    void inject(CatalogStore).load();
  }

  protected readonly member = computed(() => this.auth.status() === 'authenticated');

  /**
   * No celular, quem tem as abas precisa de espaço embaixo para o fim da página não ficar atrás delas. Quem não
   * entrou termina a página no rodapé com o nome, então não sobra espaço embaixo dele.
   */
  protected readonly hostClass = computed(() => {
    const status = this.auth.status();
    if (status === 'authenticated') {
      return 'block pb-[calc(76px+env(safe-area-inset-bottom)+24px)] md:pb-0';
    }
    return status === 'anonymous' ? 'block' : 'block pb-6 md:pb-0';
  });
}
