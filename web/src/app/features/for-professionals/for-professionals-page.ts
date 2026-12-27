import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { EXAMPLE_NOTE } from '../../shared/content/example-data';
import { BenefitCard } from '../../shared/ui/benefit-card/benefit-card';
import { Button } from '../../shared/ui/button/button';
import { Chip } from '../../shared/ui/chip/chip';
import { FaqList } from '../../shared/ui/faq-list/faq-list';
import { Icon } from '../../shared/ui/icon/icon';
import { PhoneTop } from '../../shared/ui/phone-top/phone-top';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import {
  BENEFITS,
  BENEFITS_TITLE,
  EXAMPLE_PROFILE,
  FAQ_TITLE,
  FINAL_CTA,
  HERO,
  START,
  professionalFaq,
} from './for-professionals-content';

/**
 * "Para profissionais" (desenho aprovado em 2026-12-18, com a Garantia de 30 dias): o convite para quem presta
 * serviço, com o topo, os quatro passos até o primeiro pedido, o que muda para o profissional, as perguntas
 * frequentes e o convite final. Uma rota só, responsiva: o cabeçalho da web (a partir de 768 px) e o topo do
 * celular se trocam. "Quero ser profissional Zelafy" leva a `/atender`; quem ainda não entrou passa pela tela
 * de entrar e volta para lá. Os dados do cartão do topo são fictícios e o rodapé avisa.
 */
@Component({
  selector: 'zf-for-professionals-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BenefitCard, Button, Chip, FaqList, Icon, PhoneTop, RouterLink, SiteFooter, SiteHeader],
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
              {{ hero.title }}
            </h1>
            <p class="text-ink-muted m-0 max-w-[540px] text-base leading-normal md:text-lg">
              {{ hero.text }}
            </p>
            <div class="flex flex-wrap gap-3">
              <a
                zfButton="compact"
                routerLink="/atender"
                class="h-14 w-full rounded-[14px] px-[26px] text-base md:w-auto"
              >
                {{ hero.primaryButton }}
              </a>
              <a
                zfButton="outline"
                routerLink="/para-profissionais"
                fragment="como"
                class="h-14 w-full rounded-[14px] px-[26px] text-base md:w-auto"
              >
                {{ hero.secondaryButton }}
              </a>
            </div>
            <span class="text-ink-muted text-sm font-semibold">{{ hero.note }}</span>
          </div>

          <div
            class="bg-panel border-on-panel-line flex min-w-0 flex-[1_1_380px] flex-col gap-[18px] rounded-3xl border p-5 text-white md:p-6"
          >
            <div class="flex items-center justify-between gap-3">
              <span class="text-on-panel text-[13px] font-semibold">{{ example.title }}</span>
              <zf-chip tone="verified">{{ example.badge }}</zf-chip>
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
            </div>
            <ul role="list" class="m-0 flex list-none flex-wrap gap-2 p-0">
              @for (tag of example.tags; track tag) {
                <li
                  class="border-on-panel-line inline-flex h-7 items-center rounded-2xl border px-3 text-[13px] font-semibold"
                >
                  {{ tag }}
                </li>
              }
            </ul>
            <div class="border-on-panel-line flex flex-col gap-2.5 border-t pt-4">
              <span class="text-on-panel text-[13px] font-semibold">
                {{ example.requestTitle }}
              </span>
              <div class="flex items-center gap-2.5 rounded-[14px] bg-white p-3 text-[#0c1343]">
                <span class="flex min-w-0 flex-1 flex-col">
                  <b class="text-sm">{{ example.request.name }}</b>
                  <span class="text-xs text-[#565b7e]">{{ example.request.detail }}</span>
                </span>
                <span
                  class="bg-brand text-on-brand inline-flex h-[34px] items-center rounded-[10px] px-3 text-xs font-bold whitespace-nowrap"
                >
                  {{ example.request.button }}
                </span>
              </div>
            </div>
          </div>
        </div>
      </section>

      <section
        id="como"
        class="mx-auto flex max-w-[1228px] flex-col gap-[18px] px-5 pt-10 pb-2 md:gap-7 md:px-6 md:pt-[72px] md:pb-6"
      >
        <div class="flex max-w-[760px] flex-col gap-2.5 md:gap-3">
          <span class="text-link text-xs font-extrabold tracking-[0.08em] uppercase">
            {{ start.eyebrow }}
          </span>
          <h2 class="m-0 text-[27px] leading-[1.12] md:text-[40px] md:leading-[1.1]">
            {{ start.title }}
          </h2>
        </div>
        <ol
          role="list"
          class="m-0 grid list-none grid-cols-1 gap-3.5 p-0 md:grid-cols-2 md:gap-5 lg:grid-cols-4"
        >
          @for (step of start.steps; track step.title; let n = $index) {
            <li class="border-line bg-surface flex flex-col gap-3 rounded-[22px] border p-5 md:p-6">
              <span
                aria-hidden="true"
                class="bg-brand text-on-brand flex size-[34px] flex-none items-center justify-center rounded-full text-[15px] font-extrabold"
              >
                {{ n + 1 }}
              </span>
              <h3 class="m-0 text-lg leading-tight font-extrabold tracking-[-0.02em]">
                {{ step.title }}
              </h3>
              <p class="text-ink-muted m-0 text-[15px] leading-[1.55]">{{ step.text }}</p>
            </li>
          }
        </ol>
        <div
          class="border-line bg-surface-soft flex items-start gap-3 rounded-2xl border px-[18px] py-4"
        >
          <zf-icon name="shield-check" class="text-link mt-px" [size]="22" [strokeWidth]="2" />
          <p class="m-0 text-[15px] leading-[1.55]">{{ start.sealNote }}</p>
        </div>
      </section>

      <section
        class="mx-auto flex max-w-[1228px] flex-col gap-4 px-5 pt-8 pb-10 md:gap-6 md:px-6 md:pt-12 md:pb-[72px]"
      >
        <h2 class="m-0 text-[25px] md:text-4xl">{{ benefitsTitle }}</h2>
        <ul
          role="list"
          class="m-0 grid list-none grid-cols-1 gap-3.5 p-0 md:grid-cols-2 md:gap-5 lg:grid-cols-3"
        >
          @for (benefit of benefits; track benefit.title) {
            <li>
              <zf-benefit-card [title]="benefit.title" [text]="benefit.text" [level]="3" />
            </li>
          }
        </ul>
      </section>

      <section id="duvidas" class="bg-surface-soft">
        <div
          class="mx-auto flex max-w-[1228px] flex-col gap-4 px-5 py-10 md:gap-7 md:px-6 md:py-[72px]"
        >
          <h2 class="m-0 text-[25px] md:text-4xl">{{ faqTitle }}</h2>
          <div class="grid grid-cols-1 items-start gap-2.5 md:grid-cols-2 md:gap-x-8">
            <zf-faq-list [items]="firstFaq()" />
            <zf-faq-list [items]="secondFaq()" [openFirst]="false" />
          </div>
        </div>
      </section>

      <section class="mx-auto max-w-[1228px] px-5 py-8 md:px-6 md:py-[72px]">
        <div
          class="bg-brand text-on-brand flex flex-wrap items-center justify-between gap-6 rounded-3xl px-[22px] py-[26px] md:gap-7 md:rounded-[28px] md:p-12"
        >
          <div class="flex min-w-0 flex-[1_1_440px] flex-col gap-2.5">
            <h2 class="m-0 text-[28px] leading-[1.1] md:text-[38px]">{{ finalCta.title }}</h2>
            <p class="m-0 max-w-[560px] text-[15px] leading-normal opacity-90 md:text-[17px]">
              {{ finalCta.text }}
            </p>
          </div>
          <div class="flex w-full flex-col gap-3 md:w-auto md:flex-row">
            <a
              zfButton="compact"
              routerLink="/atender"
              class="bg-accent text-on-accent h-[52px] rounded-[14px] px-6 text-base md:h-14"
            >
              {{ finalCta.primaryButton }}
            </a>
            <a
              zfButton="compact"
              routerLink="/como-funciona"
              class="h-[52px] rounded-[14px] bg-white px-6 text-base text-[#0c1343] md:h-14"
            >
              {{ finalCta.secondaryButton }}
            </a>
          </div>
        </div>
      </section>
    </main>
    <zf-site-footer links [note]="note" />
  `,
})
export class ForProfessionalsPage {
  private readonly catalog = inject(CatalogStore);

  protected readonly hero = HERO;
  protected readonly example = EXAMPLE_PROFILE;
  protected readonly start = START;
  protected readonly benefitsTitle = BENEFITS_TITLE;
  protected readonly benefits = BENEFITS;
  protected readonly faqTitle = FAQ_TITLE;
  private readonly faq = computed(() => professionalFaq(this.catalog.cities()));
  protected readonly firstFaq = computed(() => this.faq().slice(0, this.faq().length / 2));
  protected readonly secondFaq = computed(() => this.faq().slice(this.faq().length / 2));
  protected readonly finalCta = FINAL_CTA;
  protected readonly note = EXAMPLE_NOTE;

  constructor() {
    void this.catalog.load();
  }
}
