import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../button/button';
import { Icon, IconName } from '../icon/icon';
import { Logo } from '../logo/logo';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

interface Highlight {
  readonly icon: IconName;
  readonly title: string;
  readonly text: string;
}

/**
 * A moldura das telas de entrar e de cadastro, igual ao protótipo aprovado.
 * Na web: cabeçalho com o logo e, à direita, o botão de tema e "Voltar ao início"; painel marinho com os três
 * motivos para confiar e o cartão do formulário.
 * No celular: o logo (ou o botão de voltar) no alto, com o botão de tema à direita, e o formulário direto na página.
 */
@Component({
  selector: 'zf-auth-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Button, Icon, Logo, ThemeToggle],
  template: `
    <div class="bg-page text-ink flex min-h-dvh flex-col">
      <header class="bg-surface border-line hidden border-b md:block">
        <!-- 1228 = os 1180 do protótipo mais o respiro de 24 px de cada lado: o cabeçalho tem o miolo de 1180 px -->
        <div
          class="mx-auto flex max-w-[1228px] flex-wrap items-center justify-between gap-4 px-6 py-4"
        >
          <a routerLink="/" aria-label="Zelafy, voltar ao início" class="inline-flex">
            <zf-logo />
          </a>
          <div class="flex items-center gap-2.5">
            <zf-theme-toggle />
            <a zfButton="outline" routerLink="/">Voltar ao início</a>
          </div>
        </div>
      </header>

      <div class="flex items-center justify-between px-5 pt-5 md:hidden">
        @if (showBack()) {
          <button zfButton="square" type="button" aria-label="Voltar" (click)="back.emit()">
            <zf-icon name="arrow-left" />
          </button>
        } @else {
          <zf-logo style="--zf-logo-ring: var(--zf-page)" />
        }
        <zf-theme-toggle />
      </div>

      <main
        class="mx-auto flex w-full max-w-[1180px] flex-1 flex-col md:flex-row md:flex-wrap md:items-stretch md:gap-8 md:px-6 md:py-10"
      >
        <aside
          class="bg-panel hidden min-w-0 flex-col justify-center gap-7 rounded-3xl p-10 text-white md:box-content md:flex md:flex-[1_1_440px]"
        >
          <h2 class="text-[38px] leading-[1.1] tracking-[-0.035em]">
            O serviço que você precisa, com quem você pode confiar.
          </h2>
          <ul class="border-on-panel-line m-0 flex list-none flex-col gap-5 border-t p-0 pt-6">
            @for (item of highlights; track item.title) {
              <li class="flex items-start gap-3.5">
                <span
                  class="bg-panel-raised text-accent flex size-11 flex-none items-center justify-center rounded-[14px]"
                >
                  <zf-icon [name]="item.icon" [size]="22" />
                </span>
                <span class="flex flex-col gap-0.5">
                  <span class="text-[16px] font-bold">{{ item.title }}</span>
                  <span class="text-on-panel text-[14px] leading-[1.45]">{{ item.text }}</span>
                </span>
              </li>
            }
          </ul>
        </aside>

        <section
          class="flex min-w-0 flex-1 flex-col md:mx-auto md:w-full md:max-w-[520px] md:flex-[1_1_400px] md:justify-center md:rounded-3xl md:border md:border-line md:bg-surface md:p-9"
        >
          <ng-content />
        </section>
      </main>
    </div>
  `,
})
export class AuthShell {
  /** No celular, troca o logo do alto pelo botão de voltar (as telas do código). */
  readonly showBack = input(false);
  readonly back = output();

  protected readonly highlights: readonly Highlight[] = [
    {
      icon: 'document',
      title: 'Profissionais verificados',
      text: 'Documento e endereço conferidos antes de qualquer visita.',
    },
    {
      icon: 'lock',
      title: 'Pagamento protegido',
      text: 'O valor só é liberado depois que você confirma o serviço.',
    },
    {
      icon: 'shield-check',
      title: 'Garantia Zelafy',
      text: 'Se algo der errado no serviço, a gente ajuda a resolver.',
    },
  ];
}
