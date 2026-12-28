import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { servicesLine } from '../../core/catalog/catalog-texts';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { Select, SelectOption } from '../../shared/ui/select/select';
import {
  AVATAR_TONES,
  EXAMPLE_REQUEST,
  FOR_PROFESSIONALS,
  HOW_IT_WORKS,
  QUOTES,
  SERVICE_PLACEHOLDERS,
  TRUST,
  homeFaq,
  onHome,
} from './home-content';
import { AllServices } from './all-services';
import { FoundAddress } from './found-address';
import { RequestDesk } from './request-desk';
import { ServicesMissing } from './services-missing';

/**
 * O miolo da Home na web (a partir de 768 px): topo com o pedido, os serviços do catálogo, "Como funciona", "Assim
 * chega o seu orçamento" (uma ilustração, não clicável), a faixa de confiança, as perguntas frequentes e o
 * convite aos profissionais. Os destinos ainda não construídos levam a "Em breve".
 */
@Component({
  selector: 'zf-home-web',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AllServices, Button, FoundAddress, Icon, Notice, RouterLink, Select, ServicesMissing],
  host: { class: 'hidden md:block' },
  template: `
    <section class="bg-surface-soft">
      <div class="mx-auto flex max-w-[1228px] flex-wrap items-center gap-10 px-6 py-16">
        <div class="flex min-w-0 flex-[1_1_520px] flex-col gap-[22px]">
          <h1 class="m-0 text-[50px] leading-[1.08] tracking-[-0.035em]">
            O serviço que você precisa, com quem você pode confiar.
          </h1>
          <p class="text-ink-muted m-0 max-w-[520px] text-lg leading-normal">
            Encontre profissionais verificados, pague com proteção e conte com a garantia do
            serviço.
          </p>
          <form
            class="border-line bg-surface flex flex-col gap-3 rounded-[18px] border p-4"
            novalidate
            (submit)="submit($event)"
          >
            <div class="flex flex-wrap gap-3">
              <zf-select
                class="min-w-0 flex-[1_1_200px]"
                label="Categoria"
                placeholder="Escolha a categoria"
                searchLabel="Buscar categoria"
                emptyText="Nenhuma categoria encontrada."
                [options]="categoryOptions()"
                [invalid]="!behindWindow() && desk.categoryMissing()"
                [describedBy]="choiceProblem() ? 'home-choice-problem' : null"
                [value]="desk.category()?.code ?? null"
                (valueChange)="desk.chooseCategory($event)"
              />
              <zf-select
                class="min-w-0 flex-[1_1_200px]"
                label="Serviço"
                emptyText="Escolha antes a categoria."
                searchLabel="Buscar serviço"
                [placeholder]="
                  desk.category() ? 'O que precisa ser feito?' : 'Escolha antes a categoria'
                "
                [options]="serviceOptions()"
                [invalid]="!behindWindow() && desk.category() !== null && desk.serviceMissing()"
                [describedBy]="choiceProblem() ? 'home-choice-problem' : null"
                [value]="desk.service()?.code ?? null"
                (valueChange)="desk.chooseService($event)"
              />
            </div>
            <div class="flex flex-wrap items-end gap-3">
              <div class="flex min-w-0 flex-[1_1_200px] flex-col gap-1.5">
                <label for="home-cep" class="text-ink-muted text-xs font-bold">CEP</label>
                <input
                  id="home-cep"
                  type="text"
                  inputmode="numeric"
                  autocomplete="postal-code"
                  placeholder="89010-000"
                  class="bg-surface text-ink placeholder:text-ink-muted box-border h-[52px] w-full rounded-xl border-[1.5px] px-3.5 text-[15px] font-semibold placeholder:font-medium"
                  [class]="postalCodeProblem() ? 'border-danger' : 'border-field-line'"
                  [attr.aria-invalid]="postalCodeProblem() ? 'true' : null"
                  [attr.aria-describedby]="postalCodeProblem() ? 'home-cep-problem' : null"
                  [value]="desk.postalCode()"
                  (input)="writePostalCode($event)"
                />
              </div>
              <button
                zfButton="compact"
                type="submit"
                class="h-[52px] flex-[1_1_200px]"
                [attr.aria-busy]="desk.busy() ? 'true' : null"
              >
                Pedir orçamentos
              </button>
            </div>
            <zf-found-address [live]="!behindWindow()" />
            @if (choiceProblem(); as text) {
              <zf-notice id="home-choice-problem" kind="error">{{ text }}</zf-notice>
            }
            @if (postalCodeProblem(); as text) {
              <zf-notice id="home-cep-problem" kind="error">{{ text }}</zf-notice>
            }
          </form>
        </div>

        <div
          class="bg-panel flex min-w-0 flex-[1_1_428px] flex-col gap-[18px] rounded-3xl p-6 text-white dark:shadow-[inset_0_0_0_1px_var(--zf-border)]"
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

    <section class="mx-auto max-w-[1228px] px-6 pt-16 pb-6">
      <h2 class="m-0 mb-6 text-[30px]">O que você precisa?</h2>
      @if (catalog.failed()) {
        <zf-services-missing />
      }
      <div class="grid grid-cols-[repeat(auto-fit,minmax(320px,1fr))] gap-5">
        @for (service of featured(); track service.code) {
          <button
            type="button"
            aria-haspopup="dialog"
            class="border-line bg-surface flex cursor-pointer flex-col items-start gap-3 rounded-[20px] border p-6 text-left"
            (click)="desk.open(service.code)"
          >
            <span
              class="bg-surface-soft text-link flex size-[52px] items-center justify-center rounded-2xl"
            >
              <zf-icon [name]="service.icon" [size]="26" [strokeWidth]="1.8" />
            </span>
            <span class="text-xl font-extrabold tracking-[-0.02em]">{{ service.name }}</span>
            <span class="text-ink-muted text-[15px] leading-[1.45]">{{ service.description }}</span>
            <span class="text-link text-sm font-bold">Pedir orçamento</span>
          </button>
        }
        @if (!catalog.ready() && !catalog.failed()) {
          @for (card of placeholders; track card) {
            <div
              aria-hidden="true"
              class="border-line bg-surface h-[222px] animate-pulse rounded-[20px] border"
            ></div>
          }
        }
      </div>
      <zf-all-services class="mt-6 flex justify-center" />
    </section>

    <section id="como" class="mx-auto max-w-[1228px] px-6 py-12">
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

    <section id="orcamentos" class="border-line bg-surface border-y">
      <div class="mx-auto flex max-w-[1228px] flex-wrap items-center gap-14 px-6 py-[72px]">
        <div class="flex min-w-0 flex-[1_1_400px] flex-col gap-5">
          <span class="text-link text-xs font-extrabold tracking-[0.08em] uppercase">
            Orçamentos
          </span>
          <h2 class="m-0 text-[38px] leading-[1.12] tracking-[-0.035em]">{{ quotes.title }}</h2>
          <p class="text-ink-muted m-0 max-w-[460px] text-[17px] leading-[1.55]">
            {{ quotes.textWeb }}
          </p>
          <ul role="list" class="m-0 flex list-none flex-col gap-3 p-0">
            @for (point of quotes.points; track point) {
              <li class="flex items-center gap-3 text-base font-semibold">
                <span
                  aria-hidden="true"
                  class="bg-accent text-on-accent flex size-[26px] flex-none items-center justify-center rounded-full"
                >
                  <zf-icon name="check" [size]="15" [strokeWidth]="3" />
                </span>
                {{ point }}
              </li>
            }
          </ul>
          <a zfButton="compact" routerLink="/pedir" class="h-[52px] self-start px-7">
            {{ quotes.cta }}
          </a>
        </div>

        <!-- Ilustração, não botão: painel chapado, sem borda de cartão, sem seta e sem hover, com a base
             esmaecendo como numa captura de tela. Para o leitor de tela é uma imagem com descrição. -->
        <div
          role="img"
          [attr.aria-label]="quotes.label"
          class="bg-surface-soft pointer-events-none relative min-w-0 flex-[1_1_504px] cursor-default overflow-hidden rounded-[28px] px-8 pt-8 select-none"
        >
          <div
            class="bg-surface flex min-h-[380px] flex-col gap-1.5 rounded-t-[20px] px-[22px] pt-[22px]"
          >
            <div class="flex items-center justify-between gap-3">
              <div class="flex flex-col gap-0.5">
                <span class="text-ink-muted text-xs font-semibold">Seu pedido</span>
                <span class="text-[17px] font-extrabold tracking-[-0.02em]">
                  {{ quotes.request }}
                </span>
              </div>
              <span
                class="bg-info text-on-info flex h-7 flex-none items-center rounded-[14px] px-3 text-xs font-bold"
              >
                {{ quotes.items.length }} orçamentos
              </span>
            </div>
            <div class="mt-2.5 flex flex-col">
              @for (quote of quotes.items; track quote.name) {
                <div class="border-line flex items-center gap-3.5 border-t py-4">
                  <div
                    class="flex size-12 flex-none items-center justify-center rounded-full text-base font-bold"
                    [class]="tones[quote.tone]"
                  >
                    {{ quote.initials }}
                  </div>
                  <div class="flex min-w-0 flex-1 flex-col gap-[5px]">
                    <span class="text-base font-bold">{{ quote.name }}</span>
                    <span class="text-ink-muted flex items-center gap-1.5 text-xs font-semibold">
                      <zf-icon
                        name="shield-check"
                        class="text-on-verified"
                        [size]="14"
                        [strokeWidth]="2.2"
                      />
                      <span
                        ><b class="text-on-verified font-bold">Verificado</b> · prazo:
                        {{ quote.deadline }}</span
                      >
                    </span>
                  </div>
                  <span class="flex-none text-[22px] font-extrabold tracking-[-0.02em]">
                    {{ quote.price }}
                  </span>
                </div>
              }
            </div>
          </div>
          <div
            aria-hidden="true"
            class="pointer-events-none absolute inset-x-0 bottom-0 h-[120px] [background:linear-gradient(to_bottom,transparent,var(--zf-surface-soft)_85%)]"
          ></div>
        </div>
      </div>
    </section>

    <section
      id="garantia"
      class="bg-panel text-white dark:shadow-[inset_0_0_0_1px_var(--zf-border)]"
    >
      <div
        class="mx-auto grid max-w-[1228px] grid-cols-[repeat(auto-fit,minmax(260px,1fr))] gap-7 px-6 py-12"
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

    <section id="duvidas" class="mx-auto max-w-[1228px] px-6 py-[72px]">
      <div class="flex flex-wrap items-start gap-x-[72px] gap-y-10">
        <div class="flex min-w-0 flex-[1_1_280px] flex-col gap-3">
          <h2 class="m-0 text-[34px] leading-[1.12] tracking-[-0.035em]">Perguntas frequentes</h2>
          <p class="text-ink-muted m-0 text-base leading-normal">
            O que você precisa saber antes de pedir o seu primeiro orçamento.
          </p>
        </div>
        <div class="flex min-w-0 flex-[2_1_520px] flex-col">
          @for (item of faq(); track item.question) {
            <div class="border-line flex flex-col gap-2 border-t py-[22px]">
              <h3 class="m-0 text-lg tracking-[-0.02em]">{{ item.question }}</h3>
              <p class="text-ink-muted m-0 text-[15px] leading-[1.55]">{{ item.answer }}</p>
            </div>
          }
        </div>
      </div>
    </section>

    <section id="para-profissionais" class="px-6 pb-[72px]">
      <div
        class="bg-brand text-on-brand mx-auto flex max-w-[1132px] flex-wrap items-center justify-between gap-8 rounded-[28px] p-12"
      >
        <div class="flex min-w-0 flex-[1_1_440px] flex-col gap-3.5">
          <span class="text-accent text-xs font-extrabold tracking-[0.08em] uppercase">
            {{ forProfessionals.eyebrow }}
          </span>
          <h2 class="m-0 max-w-[560px] text-[34px] leading-[1.12] tracking-[-0.035em] text-balance">
            {{ forProfessionals.title }}
          </h2>
          <p class="text-on-brand/90 m-0 max-w-[520px] text-base leading-[1.55]">
            {{ forProfessionals.text }}
          </p>
        </div>
        <a
          zfButton="compact"
          routerLink="/atender"
          class="bg-accent text-on-accent h-14 flex-none rounded-[14px] px-8 text-base font-extrabold"
        >
          {{ forProfessionals.button }}
        </a>
      </div>
    </section>
  `,
})
export class HomeWeb {
  protected readonly catalog = inject(CatalogStore);
  protected readonly featured = computed(() => onHome(this.catalog.categories()));
  protected readonly placeholders = SERVICE_PLACEHOLDERS;
  protected readonly desk = inject(RequestDesk);
  protected readonly categoryOptions = computed<readonly SelectOption[]>(() =>
    this.catalog.categories().map((category) => ({
      value: category.code,
      label: category.name,
      hint: servicesLine(category.services),
      icon: category.icon,
    })),
  );
  protected readonly serviceOptions = computed<readonly SelectOption[]>(
    () =>
      this.desk.category()?.services.map(({ code, name }) => ({ value: code, label: name })) ?? [],
  );
  /** Com a janela aberta, quem diz o que falta é ela: o formulário, atrás, fica quieto. */
  protected readonly behindWindow = computed(() => this.desk.step() !== null);
  protected readonly choiceProblem = computed(() => {
    if (this.behindWindow() || !this.desk.serviceMissing()) {
      return null;
    }
    return this.desk.category() ? 'Escolha o serviço.' : 'Escolha a categoria e o serviço.';
  });
  protected readonly postalCodeProblem = computed(() =>
    this.behindWindow() ? null : this.desk.postalCodeProblem(),
  );
  protected readonly example = EXAMPLE_REQUEST;
  protected readonly steps = HOW_IT_WORKS;
  protected readonly trust = TRUST;
  protected readonly quotes = QUOTES;
  protected readonly faq = computed(() => homeFaq(this.catalog.cities()));
  protected readonly forProfessionals = FOR_PROFESSIONALS;
  protected readonly tones = AVATAR_TONES;

  protected writePostalCode(event: Event): void {
    const field = event.target as HTMLInputElement;
    this.desk.writePostalCode(field.value);
    // Escreve de volta: uma letra recusada não muda o valor guardado, e o Angular não repintaria o campo.
    field.value = this.desk.postalCode();
  }

  protected submit(event: Event): void {
    event.preventDefault();
    void this.desk.proceed();
  }
}
