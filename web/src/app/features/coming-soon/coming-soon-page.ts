import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Logo } from '../../shared/ui/logo/logo';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';

/**
 * "Em breve" (desenho aprovado em 2026-12-14): o destino de tudo o que a Home mostra e ainda não foi
 * construído (pedir orçamentos, os serviços, Pedidos, Mensagens, "Como funciona", "Para profissionais").
 * Não diz quando fica pronto: não há data para prometer.
 */
@Component({
  selector: 'zf-coming-soon-page',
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
        Em breve
      </span>
      <div class="flex flex-col gap-2 md:gap-5">
        <h1
          class="m-0 text-[27px] leading-[1.15] md:text-[44px] md:leading-[1.08] md:tracking-[-0.035em]"
        >
          Estamos preparando esta parte
        </h1>
        <p class="text-ink-muted m-0 text-[15px] leading-normal md:text-lg">
          Ela ainda não está disponível. Enquanto isso, você pode voltar ao início.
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
export class ComingSoonPage {}
