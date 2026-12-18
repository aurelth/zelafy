import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Chip } from '../../shared/ui/chip/chip';
import { Icon } from '../../shared/ui/icon/icon';
import { StepCard } from '../../shared/ui/step-card/step-card';
import { CLIENT, PROFESSIONAL } from './how-it-works-content';

/**
 * "Para quem precisa de um serviço": os cinco passos do cliente, cada um com o seu desenho de exemplo, e o
 * cartão azul que fecha a grade. Os nomes e os preços dos desenhos são fictícios (a página avisa no rodapé).
 * "Pedir orçamentos" ainda leva a "Em breve": o pedido de orçamento ainda não existe.
 */
@Component({
  selector: 'zf-how-it-works-client',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Chip, Icon, RouterLink, StepCard],
  host: { class: 'block' },
  template: `
    <section id="cliente" class="mx-auto max-w-[1228px] px-5 py-10 md:px-6 md:py-[72px]">
      <div class="mb-6 flex flex-col gap-2.5 md:mb-8 md:gap-3.5">
        <span class="text-link text-xs font-extrabold tracking-[0.08em] uppercase">
          {{ content.eyebrow }}
        </span>
        <h2 class="m-0 max-w-[760px] text-[29px] leading-[1.12] md:text-[40px] md:leading-[1.1]">
          {{ content.title }}
        </h2>
        <p class="text-ink-muted m-0 max-w-[640px] text-base leading-[1.55]">
          {{ content.text }}
        </p>
      </div>
      <ol
        role="list"
        class="m-0 grid list-none grid-cols-1 gap-3.5 p-0 md:grid-cols-2 md:gap-5 lg:grid-cols-3"
      >
        <li>
          <zf-step-card [number]="1" [title]="steps[0].title" [text]="steps[0].text">
            <div class="flex flex-wrap gap-2">
              <zf-chip>Descreva o serviço</zf-chip>
              <zf-chip>CEP 89010-000</zf-chip>
              <zf-chip>3 fotos</zf-chip>
            </div>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="2" [title]="steps[1].title" [text]="steps[1].text">
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <span
                class="bg-surface-soft text-ink flex size-10 flex-none items-center justify-center rounded-full text-sm font-bold"
              >
                RP
              </span>
              <span class="flex min-w-0 flex-1 flex-col">
                <b class="text-sm">Rafael P.</b>
                <span class="text-ink-muted text-xs">★ 4,8 · Verificado</span>
              </span>
              <b class="text-base">R$ 380</b>
            </div>
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <span
                class="bg-accent-soft text-on-accent flex size-10 flex-none items-center justify-center rounded-full text-sm font-bold"
              >
                TA
              </span>
              <span class="flex min-w-0 flex-1 flex-col">
                <b class="text-sm">Thiago A.</b>
                <span class="text-ink-muted text-xs">★ 4,9 · Verificado</span>
              </span>
              <b class="text-base">R$ 350</b>
            </div>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="3" [title]="steps[2].title" [text]="steps[2].text">
            <zf-chip tone="accent">Pagamento protegido</zf-chip>
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <zf-icon name="lock" class="text-link" [size]="18" />
              <span class="text-[13px] font-semibold">R$ 380 guardado até a sua confirmação</span>
            </div>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="4" [title]="steps[3].title" [text]="steps[3].text">
            <div
              class="border-line bg-surface self-start rounded-[14px_14px_14px_4px] border px-3 py-[9px] text-[13px] font-semibold"
            >
              Posso passar amanhã às 9h?
            </div>
            <zf-chip>Qui · 9h · Visita</zf-chip>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="5" [title]="steps[4].title" [text]="steps[4].text">
            <span class="text-accent text-[22px] tracking-[2px]">★★★★★</span>
            <zf-chip>Serviço confirmado</zf-chip>
          </zf-step-card>
        </li>
        <li
          class="bg-brand text-on-brand flex flex-col justify-center gap-3 rounded-[22px] p-7 md:col-span-2 lg:col-span-1"
        >
          <h3 class="m-0 text-[26px] leading-[1.15]">{{ content.cta.title }}</h3>
          <p class="m-0 text-[15px] leading-normal opacity-90">{{ content.cta.text }}</p>
          <a
            zfButton="compact"
            routerLink="/em-breve"
            class="mt-1.5 h-[52px] self-start bg-white px-6 text-[15px] text-[#0c1343]"
          >
            {{ content.cta.button }}
          </a>
        </li>
      </ol>
    </section>
  `,
})
export class HowItWorksClient {
  protected readonly content = CLIENT;
  protected readonly steps = CLIENT.steps;
}

/**
 * "Para quem presta serviço": os cinco passos do profissional, o cartão amarelo que fecha a grade e os quatro
 * motivos de "O que muda para você". "Quero ser profissional Zelafy" leva a `/atender`; quem ainda não entrou
 * passa pela tela de entrar e volta para lá.
 */
@Component({
  selector: 'zf-how-it-works-professional',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Chip, Icon, RouterLink, StepCard],
  host: { class: 'bg-surface-soft block' },
  template: `
    <section id="profissional" class="mx-auto max-w-[1228px] px-5 py-10 md:px-6 md:py-[72px]">
      <div class="mb-6 flex flex-col gap-2.5 md:mb-8 md:gap-3.5">
        <span class="text-link text-xs font-extrabold tracking-[0.08em] uppercase">
          {{ content.eyebrow }}
        </span>
        <h2 class="m-0 max-w-[760px] text-[29px] leading-[1.12] md:text-[40px] md:leading-[1.1]">
          {{ content.title }}
        </h2>
        <p class="text-ink-muted m-0 max-w-[640px] text-base leading-[1.55]">
          {{ content.text }}
        </p>
      </div>
      <ol
        role="list"
        class="m-0 grid list-none grid-cols-1 gap-3.5 p-0 md:grid-cols-2 md:gap-5 lg:grid-cols-3"
      >
        <li>
          <zf-step-card [number]="1" [title]="steps[0].title" [text]="steps[0].text">
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <span
                class="bg-surface-soft text-ink flex size-10 flex-none items-center justify-center rounded-full text-sm font-bold"
              >
                RP
              </span>
              <span class="flex min-w-0 flex-1 flex-col">
                <b class="text-sm">Seu nome</b>
                <span class="text-ink-muted text-xs">Documento e endereço conferidos</span>
              </span>
            </div>
            <zf-chip tone="verified">Profissional verificado</zf-chip>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="2" [title]="steps[1].title" [text]="steps[1].text">
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <span class="flex min-w-0 flex-1 flex-col">
                <b class="text-sm">Novo pedido</b>
                <span class="text-ink-muted text-xs">3,4 km de você · 3 fotos</span>
              </span>
              <span
                class="bg-brand text-on-brand inline-flex h-8 items-center rounded-[10px] px-3 text-xs font-bold whitespace-nowrap"
              >
                Enviar orçamento
              </span>
            </div>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="3" [title]="steps[2].title" [text]="steps[2].text">
            <zf-chip tone="accent">Pagamento protegido</zf-chip>
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <zf-icon name="lock" class="text-link" [size]="18" />
              <span class="text-[13px] font-semibold">Cliente já pagou · R$ 380 guardado</span>
            </div>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="4" [title]="steps[3].title" [text]="steps[3].text">
            <div class="flex flex-wrap gap-2">
              <zf-chip>Qui · 9h · Visita</zf-chip>
              <zf-chip>Sex · 14h · Serviço</zf-chip>
            </div>
            <div
              class="border-line bg-surface self-start rounded-[14px_14px_4px_14px] border px-3 py-[9px] text-[13px] font-semibold"
            >
              Confirmado, nos vemos às 9h.
            </div>
          </zf-step-card>
        </li>
        <li>
          <zf-step-card [number]="5" [title]="steps[4].title" [text]="steps[4].text">
            <div
              class="border-line bg-surface flex items-center gap-2.5 rounded-[14px] border p-2.5"
            >
              <span class="flex min-w-0 flex-1 flex-col">
                <b class="text-sm">Serviço concluído</b>
                <span class="text-ink-muted text-xs">Cliente confirmou</span>
              </span>
              <span class="text-link text-[13px] font-bold">Ver extrato</span>
            </div>
            <div class="flex items-center gap-2.5">
              <span class="text-accent text-lg tracking-[2px]">★★★★★</span>
              <span class="text-ink-muted text-xs">Nova avaliação</span>
            </div>
          </zf-step-card>
        </li>
        <li
          class="bg-accent text-on-accent flex flex-col justify-center gap-3 rounded-[22px] p-7 md:col-span-2 lg:col-span-1"
        >
          <h3 class="m-0 text-[26px] leading-[1.15]">{{ content.cta.title }}</h3>
          <p class="m-0 text-[15px] leading-normal">{{ content.cta.text }}</p>
          <a
            zfButton="compact"
            routerLink="/atender"
            class="mt-1.5 h-[52px] self-start bg-[#0c1343] px-6 text-[15px] text-white"
          >
            {{ content.cta.button }}
          </a>
        </li>
      </ol>

      <h3 class="m-0 mt-10 mb-4 text-[22px] md:mt-12 md:text-2xl">{{ content.benefitsTitle }}</h3>
      <ul
        role="list"
        class="m-0 grid list-none grid-cols-1 gap-3.5 p-0 md:grid-cols-2 md:gap-4 lg:grid-cols-4"
      >
        @for (benefit of content.benefits; track benefit.title) {
          <li class="border-line bg-surface flex flex-col gap-2 rounded-[18px] border p-[22px]">
            <span aria-hidden="true" class="bg-accent mb-1 block h-[3px] w-8 rounded-sm"></span>
            <h4 class="m-0 text-[17px] leading-[1.25] font-extrabold tracking-[-0.02em]">
              {{ benefit.title }}
            </h4>
            <p class="text-ink-muted m-0 text-[15px] leading-[1.5]">{{ benefit.text }}</p>
          </li>
        }
      </ul>
    </section>
  `,
})
export class HowItWorksProfessional {
  protected readonly content = PROFESSIONAL;
  protected readonly steps = PROFESSIONAL.steps;
}
