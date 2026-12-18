import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Logo } from '../logo/logo';

/**
 * O logo do Zelafy como link para a Home. Todo logo de topo de tela usa este componente, para clicar nele
 * levar sempre ao início (o painel de administração tem o seu próprio, que leva ao `/admin`). A cor do anel
 * do ponto amarelo (`--zf-logo-ring`) vale do mesmo jeito: quem usa pode passá-la no `style`.
 */
@Component({
  selector: 'zf-logo-link',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Logo, RouterLink],
  host: { class: 'inline-flex' },
  template: `
    <a routerLink="/" aria-label="Zelafy, voltar ao início" class="inline-flex">
      <zf-logo />
    </a>
  `,
})
export class LogoLink {}
