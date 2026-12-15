import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Select, SelectOption } from '../../shared/ui/select/select';
import {
  AVATAR_TONES,
  EXAMPLE_REQUEST,
  HOW_IT_WORKS,
  PROFESSIONALS,
  SERVICES,
  TRUST,
} from './home-content';

/**
 * O miolo da Home na web (a partir de 768 px): topo com o pedido, os seis serviços, "Como funciona", a faixa
 * de confiança e os profissionais de exemplo. Os destinos ainda não construídos levam a "Em breve".
 */
@Component({
  selector: 'zf-home-web',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink, Select],
  host: { class: 'hidden md:block' },
  template: `
    <section class="bg-surface-soft">
      <div class="mx-auto flex max-w-[1180px] flex-wrap items-center gap-10 px-6 py-16">
        <div class="flex min-w-0 flex-[1_1_520px] flex-col gap-[22px]">
          <h1 class="m-0 text-[50px] leading-[1.08] tracking-[-0.035em]">
            O serviço que você precisa, com quem você pode confiar.
          </h1>
          <p class="text-ink-muted m-0 max-w-[520px] text-lg leading-normal">
            Encontre profissionais verificados, pague com proteção e conte com a garantia do
            serviço.
          </p>
          <form
            class="border-line bg-surface flex flex-wrap items-end gap-3 rounded-[18px] border p-3.5"
            (submit)="comingSoon($event)"
          >
            <zf-select
              class="flex-[1_1_200px]"
              label="Serviço"
              placeholder="Escolha o serviço"
              searchLabel="Buscar serviço"
              emptyText="Nenhum serviço encontrado."
              [options]="serviceOptions"
              [(value)]="chosenService"
            />
            <div class="flex flex-[1_1_140px] flex-col gap-1.5">
              <label for="home-cep" class="text-ink-muted text-xs font-bold">CEP</label>
              <input
                id="home-cep"
                type="text"
                inputmode="numeric"
                autocomplete="postal-code"
                placeholder="89010-000"
                class="border-line bg-surface text-ink placeholder:text-ink-muted box-border h-[52px] rounded-xl border px-3.5 text-[15px]"
              />
            </div>
            <button zfButton="compact" type="submit" class="h-[52px] flex-[1_1_180px]">
              Pedir orçamentos
            </button>
          </form>
        </div>

        <div
          class="bg-panel flex min-w-0 flex-[1_1_380px] flex-col gap-[18px] rounded-3xl p-6 text-white dark:shadow-[inset_0_0_0_1px_var(--zf-border)]"
        >
          <div class="flex items-center justify-between gap-3">
            <span class="text-on-panel text-[13px] font-semibold">{{ example.title }}</span>
            <span
              class="bg-accent text-on-accent flex h-[26px] items-center rounded-[13px] px-2.5 text-xs font-bold"
            >
              {{ example.badge }}
            </span>
          </div>
          <div class="flex items-center gap-3.5">
            <div
              class="bg-surface-soft text-ink flex size-[52px] flex-none items-center justify-center rounded-full text-[17px] font-bold"
            >
              {{ example.initials }}
            </div>
            <div class="flex flex-1 flex-col gap-[3px]">
              <span class="text-[17px] font-bold">{{ example.name }}</span>
              <span class="text-on-panel text-[13px]">{{ example.summary }}</span>
            </div>
            <span class="text-[26px] font-extrabold tracking-[-0.02em]">{{ example.price }}</span>
          </div>
          <ol
            role="list"
            class="m-0 flex list-none flex-col gap-3 border-t border-[#2a3270] p-0 pt-4"
          >
            @for (step of example.steps; track step.text; let n = $index) {
              <li class="flex items-center gap-3">
                <span
                  aria-hidden="true"
                  class="flex size-[26px] flex-none items-center justify-center rounded-full text-[13px] font-extrabold"
                  [class]="step.done ? 'bg-accent text-on-accent' : 'bg-[#2a3270] text-white'"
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

    <section class="mx-auto max-w-[1180px] px-6 pt-16 pb-6">
      <h2 class="m-0 mb-6 text-[30px]">O que você precisa?</h2>
      <div class="grid grid-cols-[repeat(auto-fit,minmax(320px,1fr))] gap-5">
        @for (service of services; track service.name) {
          <a
            routerLink="/em-breve"
            class="border-line bg-surface flex flex-col gap-3 rounded-[20px] border p-6"
          >
            <span
              class="bg-surface-soft text-link flex size-[52px] items-center justify-center rounded-2xl"
            >
              <zf-icon [name]="service.icon" [size]="26" [strokeWidth]="1.8" />
            </span>
            <span class="text-xl font-extrabold tracking-[-0.02em]">{{ service.name }}</span>
            <span class="text-ink-muted text-[15px] leading-[1.45]">{{ service.description }}</span>
            <span class="text-link text-sm font-bold">{{ service.hint }}</span>
          </a>
        }
      </div>
    </section>

    <section id="como" class="mx-auto max-w-[1180px] px-6 py-12">
      <h2 class="m-0 mb-6 text-[30px]">Como funciona</h2>
      <ol
        role="list"
        class="m-0 grid list-none grid-cols-[repeat(auto-fit,minmax(260px,1fr))] gap-5 p-0"
      >
        @for (step of steps; track step.title; let n = $index) {
          <li class="flex items-start gap-4">
            <span
              aria-hidden="true"
              class="bg-brand text-on-brand flex size-10 flex-none items-center justify-center rounded-full text-[17px] font-extrabold"
            >
              {{ n + 1 }}
            </span>
            <div class="flex flex-col gap-1.5">
              <span class="text-lg font-bold">{{ step.title }}</span>
              <span class="text-ink-muted text-[15px] leading-normal">{{ step.text }}</span>
            </div>
          </li>
        }
      </ol>
    </section>

    <section
      id="garantia"
      class="bg-panel text-white dark:shadow-[inset_0_0_0_1px_var(--zf-border)]"
    >
      <div
        class="mx-auto grid max-w-[1180px] grid-cols-[repeat(auto-fit,minmax(260px,1fr))] gap-7 px-6 py-12"
      >
        @for (item of trust; track item.title) {
          <div class="flex flex-col gap-2">
            <span
              class="bg-accent text-on-accent flex size-11 items-center justify-center rounded-[14px]"
            >
              <zf-icon name="shield-check" [size]="22" [strokeWidth]="2" />
            </span>
            <span class="text-[19px] font-bold">{{ item.title }}</span>
            <span class="text-on-panel text-[15px] leading-normal">{{ item.text }}</span>
          </div>
        }
      </div>
    </section>

    <section id="profissionais" class="mx-auto max-w-[1180px] px-6 py-16">
      <h2 class="m-0 mb-6 text-[30px]">Profissionais verificados perto de você</h2>
      <div class="grid grid-cols-[repeat(auto-fit,minmax(300px,1fr))] gap-5">
        @for (pro of professionals; track pro.name) {
          <div class="border-line bg-surface flex items-center gap-3.5 rounded-[20px] border p-5">
            <div
              class="flex size-14 flex-none items-center justify-center rounded-full text-lg font-bold"
              [class]="tones[pro.tone]"
            >
              {{ pro.initials }}
            </div>
            <div class="flex min-w-0 flex-1 flex-col gap-[3px]">
              <span class="text-[17px] font-bold">{{ pro.name }}</span>
              <span class="text-ink-muted text-sm">{{ pro.area }} · {{ pro.distance }}</span>
              <span class="text-ink-muted text-[13px]">
                <b class="text-ink">{{ pro.rating }}</b> · {{ pro.services }}
              </span>
            </div>
            <div class="flex flex-none flex-col text-right">
              <span class="text-ink-muted text-[11px]">a partir de</span>
              <span class="text-[19px] font-extrabold">{{ pro.from }}</span>
            </div>
          </div>
        }
      </div>
    </section>
  `,
})
export class HomeWeb {
  private readonly router = inject(Router);

  protected readonly services = SERVICES;
  protected readonly serviceOptions: readonly SelectOption[] = SERVICES.map((service) => ({
    value: service.name,
    label: service.name,
    hint: service.pickerHint,
    icon: service.icon,
  }));
  /** O serviço escolhido no topo; o pedido ainda não existe, então ele não sai da tela. */
  protected readonly chosenService = signal<string | null>(null);
  protected readonly example = EXAMPLE_REQUEST;
  protected readonly steps = HOW_IT_WORKS;
  protected readonly trust = TRUST;
  protected readonly professionals = PROFESSIONALS;
  protected readonly tones = AVATAR_TONES;

  /** O pedido de orçamento ainda não existe: o formulário leva a "Em breve" e não guarda o que foi digitado. */
  protected comingSoon(event: Event): void {
    event.preventDefault();
    void this.router.navigateByUrl('/em-breve');
  }
}
