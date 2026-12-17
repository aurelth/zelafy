import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';

/**
 * O cartão "Painel administrativo" do Perfil (desenho aprovado em 2026-12-17): só aparece para quem tem o papel de
 * Admin, logo depois dos dados da pessoa e acima do convite "Quer atender pelo Zelafy?". O botão leva a `/admin`,
 * onde o servidor decide se a pessoa entra.
 */
@Component({
  selector: 'zf-admin-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
  host: { class: 'block' },
  template: `
    <section
      aria-labelledby="admin-title"
      class="border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-4 md:p-5"
    >
      <div class="flex items-start gap-3.5">
        <span
          class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-xl"
        >
          <zf-icon name="shield" [size]="22" />
        </span>
        <div class="flex flex-col gap-1">
          <h2
            id="admin-title"
            class="m-0 text-lg leading-[normal] font-extrabold tracking-[-0.02em]"
          >
            Painel administrativo
          </h2>
          <p class="text-ink-muted m-0 text-sm leading-normal">
            Confira os cadastros dos profissionais e acompanhe o que precisa de atenção.
          </p>
        </div>
      </div>
      <a zfButton routerLink="/admin" class="h-[52px] rounded-[14px] font-extrabold">
        Abrir painel administrativo
      </a>
    </section>
  `,
})
export class AdminCard {}
