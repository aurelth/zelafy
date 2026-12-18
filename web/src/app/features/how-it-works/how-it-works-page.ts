import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EXAMPLE_NOTE } from '../../shared/content/example-data';
import { Button } from '../../shared/ui/button/button';
import { Chip } from '../../shared/ui/chip/chip';
import { FaqList } from '../../shared/ui/faq-list/faq-list';
import { Icon, IconName } from '../../shared/ui/icon/icon';
import { PhoneTop } from '../../shared/ui/phone-top/phone-top';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import {
  CLIENT_FAQ,
  EXAMPLE_SERVICE,
  FAQ_TITLE,
  FINAL_CTA,
  HERO,
  PROFESSIONAL_FAQ,
  TRUST,
} from './how-it-works-content';
import { HowItWorksClient, HowItWorksProfessional } from './how-it-works-steps';

/** O ícone de cada um dos quatro compromissos da faixa escura, na ordem de `TRUST`; o quarto é a estrela. */
const TRUST_ICONS: readonly (IconName | null)[] = ['shield-check', 'lock', 'shield-check', null];

/**
 * "Como funciona" (desenho aprovado em 2026-12-12; Garantia de 30 dias aprovada em 2026-12-18): o que o Zelafy
 * faz pelos dois lados, com a parte do cliente, a faixa de confiança, a parte do profissional, as perguntas
 * frequentes e o convite final. Uma rota só, responsiva: o cabeçalho da web (a partir de 768 px) e o topo do
 * celular se trocam. Os dados dos desenhos são fictícios e o rodapé avisa.
 */
@Component({
  selector: 'zf-how-it-works-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    Chip,
    FaqList,
    HowItWorksClient,
    HowItWorksProfessional,
    Icon,
    PhoneTop,
    RouterLink,
    SiteFooter,
    SiteHeader,
  ],
  host: { class: 'block' },
  template: `
    <zf-site-header />
    <zf-phone-top />
    <main>
      <section id="topo" class="bg-surface-soft">
        <div
          class="mx-auto flex max-w-[1228px] flex-wrap items-center gap-8 px-5 pt-7 pb-8 md:gap-10 md:px-6 md:py-16"
        >
          <div class="flex min-w-0 flex-[1_1_520px] flex-col gap-3.5 md:gap-[22px]">
            <zf-chip tone="badge">{{ hero.eyebrow }}</zf-chip>
            <h1
              class="m-0 text-[31px] leading-[1.1] tracking-[-0.035em] md:text-[50px] md:leading-[1.08]"
            >
              @for (line of hero.lines; track line) {
                <span class="block">{{ line }}</span>
              }
            </h1>
            <p class="text-ink-muted m-0 max-w-[540px] text-base leading-normal md:text-lg">
              {{ hero.text }}
            </p>
            <div class="flex flex-wrap gap-3">
              <a
                zfButton="compact"
                routerLink="/como-funciona"
                fragment="cliente"
                class="h-14 w-full rounded-[14px] px-[26px] text-base md:w-auto"
              >
                {{ hero.clientButton }}
              </a>
              <a
                zfButton="outline"
                routerLink="/como-funciona"
                fragment="profissional"
                class="h-14 w-full rounded-[14px] px-[26px] text-base md:w-auto"
              >
                {{ hero.professionalButton }}
              </a>
            </div>
            <span class="text-ink-muted text-sm font-semibold">{{ hero.note }}</span>
          </div>

          <div
            class="bg-panel border-on-panel-line flex min-w-0 flex-[1_1_380px] flex-col gap-[18px] rounded-3xl border p-5 text-white md:p-6"
          >
            <div class="flex items-center justify-between gap-3">
              <span class="text-on-panel text-[13px] font-semibold">{{ example.title }}</span>
              <zf-chip tone="accent">{{ example.badge }}</zf-chip>
            </div>
            <div class="flex items-center gap-3.5">
              <div
                class="bg-surface-soft text-ink flex size-[52px] flex-none items-center justify-center rounded-full text-[17px] font-bold"
              >
                {{ example.initials }}
              </div>
              <div class="flex min-w-0 flex-1 flex-col gap-[3px]">
                <span class="text-[17px] font-bold">{{ example.name }}</span>
                <span class="text-on-panel text-[13px]">{{ example.summary }}</span>
              </div>
              <span class="text-[26px] font-extrabold tracking-[-0.02em]">{{ example.price }}</span>
            </div>
            <ol
              role="list"
              class="border-on-panel-line m-0 flex list-none flex-col gap-3 border-t p-0 pt-4"
            >
              @for (step of example.steps; track step.text; let n = $index) {
                <li class="flex items-center gap-3">
                  <span
                    aria-hidden="true"
                    class="flex size-[26px] flex-none items-center justify-center rounded-full text-[13px] font-extrabold"
                    [class]="step.done ? 'bg-accent text-on-accent' : 'bg-on-panel-line text-white'"
                  >
                    {{ step.done ? '✓' : n + 1 }}
                  </span>
                  <span
                    class="text-sm font-semibold"
                    [class]="step.done ? 'text-white' : 'text-on-panel'"
                  >
                    {{ step.text }}
                  </span>
                </li>
              }
            </ol>
          </div>
        </div>
      </section>

      <zf-how-it-works-client />

      <section
        id="confianca"
        class="bg-panel text-white dark:shadow-[inset_0_0_0_1px_var(--zf-border)]"
      >
        <div class="mx-auto max-w-[1228px] px-5 py-10 md:px-6 md:py-14">
          <h2 class="m-0 mb-6 text-[26px] md:mb-7 md:text-[32px]">Por que dá para confiar</h2>
          <ul
            role="list"
            class="m-0 grid list-none grid-cols-1 gap-6 p-0 md:grid-cols-2 lg:grid-cols-4 lg:gap-7"
          >
            @for (item of trust; track item.title; let n = $index) {
              <li class="flex flex-col gap-2">
                <span
                  aria-hidden="true"
                  class="bg-accent text-on-accent flex size-11 items-center justify-center rounded-[14px] text-xl"
                >
                  @if (trustIcons[n]; as icon) {
                    <zf-icon [name]="icon" [size]="22" [strokeWidth]="2" />
                  } @else {
                    ★
                  }
                </span>
                <h3 class="m-0 text-lg leading-[1.25] tracking-[-0.02em] md:text-[19px]">
                  {{ item.title }}
                </h3>
                <p class="text-on-panel m-0 text-[15px] leading-normal">{{ item.text }}</p>
              </li>
            }
          </ul>
        </div>
      </section>

      <zf-how-it-works-professional />

      <section
        id="duvidas"
        class="mx-auto flex max-w-[1228px] flex-col gap-5 px-5 py-10 md:gap-7 md:px-6 md:py-[72px]"
      >
        <h2 class="m-0 text-[28px] md:text-4xl">{{ faqTitle }}</h2>
        <div class="grid grid-cols-1 gap-x-7 gap-y-8 md:grid-cols-2">
          <div class="flex min-w-0 flex-col gap-3.5">
            <h3 class="m-0 text-xl">Para clientes</h3>
            <zf-faq-list [items]="clientFaq" />
          </div>
          <div class="flex min-w-0 flex-col gap-3.5">
            <h3 class="m-0 text-xl">Para profissionais</h3>
            <zf-faq-list [items]="professionalFaq" />
          </div>
        </div>
      </section>

      <section class="mx-auto max-w-[1228px] px-5 pb-8 md:px-6 md:pb-[72px]">
        <div
          class="bg-brand text-on-brand flex flex-wrap items-center justify-between gap-6 rounded-[22px] p-[22px] md:gap-8 md:rounded-[28px] md:p-12"
        >
          <div class="flex min-w-0 flex-[1_1_320px] flex-col gap-2.5">
            <h2 class="m-0 text-[30px] leading-[1.1] md:text-[38px]">{{ finalCta.title }}</h2>
            <p class="m-0 text-[15px] leading-normal opacity-90 md:text-base">
              {{ finalCta.text }}
            </p>
          </div>
          <div class="flex w-full flex-col gap-3 md:w-auto md:flex-row">
            <a
              zfButton="compact"
              routerLink="/em-breve"
              class="h-[52px] bg-white px-6 text-[15px] text-[#0c1343]"
            >
              {{ finalCta.clientButton }}
            </a>
            <a
              zfButton="compact"
              routerLink="/atender"
              class="bg-accent text-on-accent h-[52px] px-6 text-[15px]"
            >
              {{ finalCta.professionalButton }}
            </a>
          </div>
        </div>
      </section>
    </main>
    <zf-site-footer links [note]="note" />
  `,
})
export class HowItWorksPage {
  protected readonly hero = HERO;
  protected readonly example = EXAMPLE_SERVICE;
  protected readonly trust = TRUST;
  protected readonly trustIcons = TRUST_ICONS;
  protected readonly faqTitle = FAQ_TITLE;
  protected readonly clientFaq = CLIENT_FAQ;
  protected readonly professionalFaq = PROFESSIONAL_FAQ;
  protected readonly finalCta = FINAL_CTA;
  protected readonly note = EXAMPLE_NOTE;
}
