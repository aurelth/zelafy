import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../../core/auth/auth.store';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';
import { Logo } from '../logo/logo';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/**
 * O topo das páginas públicas no celular (abaixo de 768 px; na web vale o `zf-site-header`): o logo, o botão de
 * tema e a conta. Quem não entrou vê "Entrar"; quem entrou, o sino (que ainda leva a "Em breve"). Enquanto a
 * sessão é lida, a área da conta fica vazia.
 */
@Component({
  selector: 'zf-phone-top',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Logo, RouterLink, ThemeToggle],
  host: {
    class: 'border-line bg-surface flex items-center justify-between border-b px-5 py-3 md:hidden',
  },
  template: `
    <a routerLink="/" aria-label="Zelafy, voltar ao início" class="inline-flex">
      <zf-logo />
    </a>
    <div class="flex items-center gap-2">
      <zf-theme-toggle />
      @if (auth.status() === 'authenticated') {
        <a zfButton="square" routerLink="/em-breve" aria-label="Notificações">
          <zf-icon name="bell" [strokeWidth]="1.8" />
        </a>
      } @else if (auth.status() === 'anonymous') {
        <a zfButton="outline" routerLink="/entrar">Entrar</a>
      }
    </div>
  `,
})
export class PhoneTop {
  protected readonly auth = inject(AuthStore);
}
