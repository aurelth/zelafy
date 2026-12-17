import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SUPPORT_MAILTO } from '../../shared/util/support';
import { Button } from '../../shared/ui/button/button';
import { Logo } from '../../shared/ui/logo/logo';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';

/**
 * "Sem acesso" (desenho aprovado em 2026-12-17): para quem entrou, mas a conta não tem o papel de Admin e abriu o
 * painel. Mesmo molde do "Em breve", com o selo "Acesso restrito". Não diz quem é a equipe nem como alguém vira
 * Admin: só aponta o suporte, para o caso de ser um engano.
 */
@Component({
  selector: 'zf-no-access-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Logo, RouterLink, SiteHeader, ThemeToggle],
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <zf-site-header minimal />
    <main
      class="mx-auto flex w-full max-w-[560px] flex-1 flex-col items-start gap-[18px] px-5 pt-5 pb-5 md:gap-5 md:px-6 md:pt-[120px] md:pb-40"
    >
      <div class="flex w-full items-center justify-between md:hidden">
        <a routerLink="/" aria-label="Zelafy, voltar ao início" class="inline-flex">
          <zf-logo style="--zf-logo-ring: var(--zf-page)" />
        </a>
        <zf-theme-toggle />
      </div>
      <div class="h-3 md:hidden"></div>
      <span
        class="bg-verified text-on-verified flex h-8 items-center rounded-full px-3.5 text-[13px] font-bold"
      >
        Acesso restrito
      </span>
      <div class="flex flex-col gap-2 md:gap-5">
        <h1
          class="m-0 text-[27px] leading-[1.15] md:text-[44px] md:leading-[1.08] md:tracking-[-0.035em]"
        >
          Esta área é só para a equipe do Zelafy
        </h1>
        <p class="text-ink-muted m-0 text-[15px] leading-normal md:text-lg">
          A sua conta não tem acesso ao painel administrativo. Se você acha que isso é um engano,
          <a [href]="support" class="text-link font-bold underline">fale com o suporte</a>.
        </p>
      </div>
      <a
        zfButton="compact"
        routerLink="/"
        class="mt-auto h-[54px] w-full rounded-[14px] text-base md:mt-2 md:h-[52px] md:w-auto md:rounded-xl md:text-[15px]"
      >
        Voltar ao início
      </a>
    </main>
  `,
})
export class NoAccessPage {
  protected readonly support = SUPPORT_MAILTO;
}
