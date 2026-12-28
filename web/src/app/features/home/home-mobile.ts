import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { LogoLink } from '../../shared/ui/logo-link/logo-link';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';
import {
  AVATAR_TONES,
  DISCOVER,
  FOR_PROFESSIONALS,
  QUOTES,
  SERVICE_PLACEHOLDERS,
  homeFaq,
  onHome,
} from './home-content';
import { AllServices } from './all-services';
import { RequestDesk } from './request-desk';
import { ServicesMissing } from './services-missing';

/** O quadrado do ícone de cada atalho do "Conheça o Zelafy". */
const TILE_TONES = {
  brand: 'bg-surface-soft text-link',
  accent: 'bg-accent-soft text-on-accent',
} as const;

/**
 * O miolo da Home no celular (abaixo de 768 px): topo com logo, tema e o sino (quem entrou) ou "Entrar" (quem
 * não entrou), a busca, os serviços do catálogo, "Assim chega o seu orçamento" (uma ilustração, não clicável), o
 * cartão de pagamento protegido, as perguntas frequentes, o convite aos profissionais e, só para quem não
 * entrou, o "Conheça o Zelafy" (atalhos para "Como funciona" e "Para profissionais") e o rodapé com o nome e os
 * Termos de Uso e a Política de Privacidade. Tocar numa categoria abre a janela do serviço e
 * do CEP. Os destinos ainda não construídos (busca, sino) levam a "Em breve".
 */
@Component({
  selector: 'zf-home-mobile',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AllServices,
    Button,
    Icon,
    LogoLink,
    RouterLink,
    ServicesMissing,
    SiteFooter,
    ThemeToggle,
  ],
  host: { class: 'flex flex-col gap-[18px] px-5 pt-5 md:hidden' },
  template: `
    <div class="flex items-center justify-between">
      <zf-logo-link style="--zf-logo-ring: var(--zf-page)" />
      <div class="flex items-center gap-2">
        <zf-theme-toggle />
        @if (auth.status() === 'authenticated') {
          <a zfButton="square" routerLink="/em-breve" aria-label="Notificações">
            <zf-icon name="bell" [strokeWidth]="1.8" />
          </a>
        } @else if (auth.status() === 'anonymous') {
          <a zfButton="compact" routerLink="/entrar" class="h-11 rounded-[14px] px-[18px]">
            Entrar
          </a>
        }
      </div>
    </div>

    <div class="flex flex-col gap-1.5">
      <h1 class="m-0 text-[27px] leading-[1.15]">Seu serviço em boas mãos.</h1>
      <p class="text-ink-muted m-0 text-sm leading-[1.4]">
        Compare orçamentos de profissionais verificados perto de você.
      </p>
    </div>

    <form role="search" class="relative" (submit)="comingSoon($event)">
      <zf-icon
        name="search"
        class="text-ink-muted pointer-events-none absolute top-4 left-4"
        [strokeWidth]="1.8"
      />
      <input
        type="search"
        aria-label="Buscar serviço"
        placeholder="Ex.: trocar chuveiro, pintar sala"
        class="border-line bg-surface text-ink placeholder:text-ink-muted box-border h-[52px] w-full rounded-[14px] border pr-4 pl-[46px] text-[15px]"
      />
    </form>

    @if (catalog.failed()) {
      <zf-services-missing />
    }
    <div class="grid grid-cols-3 gap-2.5">
      @for (service of featured(); track service.code) {
        <button
          type="button"
          aria-haspopup="dialog"
          (click)="desk.open(service.code)"
          class="border-line bg-surface flex min-h-11 cursor-pointer flex-col items-center gap-2 rounded-[18px] border px-0.5 py-3.5"
        >
          <span
            class="bg-surface-soft text-link flex size-12 items-center justify-center rounded-[15px]"
          >
            <zf-icon [name]="service.icon" [size]="24" [strokeWidth]="1.8" />
          </span>
          <span class="text-center text-xs leading-[1.2] font-bold">{{ service.name }}</span>
        </button>
      }
      @if (!catalog.ready() && !catalog.failed()) {
        @for (card of placeholders; track card) {
          <div
            aria-hidden="true"
            class="border-line bg-surface h-[100px] animate-pulse rounded-[18px] border"
          ></div>
        }
      }
    </div>
    <zf-all-services class="-mt-1 block" />

    <!-- Ilustração, não botão: painel chapado, sem borda de cartão, sem seta e sem hover, com a base
         esmaecendo como numa captura de tela. Para o leitor de tela é uma imagem com descrição. -->
    <section class="mt-3.5 flex flex-col gap-3">
      <div class="flex flex-col gap-1.5">
        <h2 class="m-0 text-[22px] leading-[1.15]">{{ quotes.title }}</h2>
        <p class="text-ink-muted m-0 text-sm leading-[1.45]">{{ quotes.textMobile }}</p>
      </div>

      <div
        role="img"
        [attr.aria-label]="quotes.label"
        class="bg-surface-soft pointer-events-none relative cursor-default overflow-hidden rounded-[22px] px-[18px] pt-[18px] select-none"
      >
        <div class="bg-surface flex min-h-[292px] flex-col gap-1 rounded-t-2xl px-4 pt-4">
          <div class="flex items-center justify-between gap-2.5">
            <div class="flex min-w-0 flex-col gap-0.5">
              <span class="text-ink-muted text-[11px] font-semibold">Seu pedido</span>
              <span class="text-sm font-extrabold tracking-[-0.01em]">{{ quotes.request }}</span>
            </div>
            <span
              class="bg-info text-on-info flex h-[26px] flex-none items-center rounded-[13px] px-2.5 text-[11px] font-bold"
            >
              {{ quotes.items.length }} orçamentos
            </span>
          </div>
          <div class="mt-2 flex flex-col">
            @for (quote of quotes.items; track quote.name) {
              <div class="border-line flex items-center gap-3 border-t py-[13px]">
                <div
                  class="flex size-[42px] flex-none items-center justify-center rounded-full text-sm font-bold"
                  [class]="tones[quote.tone]"
                >
                  {{ quote.initials }}
                </div>
                <div class="flex min-w-0 flex-1 flex-col gap-1">
                  <span class="text-sm font-bold">{{ quote.name }}</span>
                  <span
                    class="text-ink-muted flex items-center gap-[5px] text-[11px] font-semibold whitespace-nowrap"
                  >
                    <zf-icon
                      name="shield-check"
                      class="text-on-verified"
                      [size]="13"
                      [strokeWidth]="2.2"
                    />
                    <span
                      ><b class="text-on-verified font-bold">Verificado</b> · prazo:
                      {{ quote.deadline }}</span
                    >
                  </span>
                </div>
                <span class="flex-none text-[17px] font-extrabold tracking-[-0.02em]">
                  {{ quote.price }}
                </span>
              </div>
            }
          </div>
        </div>
        <div
          aria-hidden="true"
          class="pointer-events-none absolute inset-x-0 bottom-0 h-24 [background:linear-gradient(to_bottom,transparent,var(--zf-surface-soft)_85%)]"
        ></div>
      </div>

      <a zfButton="compact" routerLink="/pedir" class="h-[52px] w-full rounded-[14px]">
        {{ quotes.cta }}
      </a>
    </section>

    <div class="bg-brand text-on-brand flex items-start gap-3 rounded-[18px] p-4">
      <zf-icon name="shield-check" class="text-accent mt-0.5" [size]="26" />
      <div class="flex flex-col gap-1">
        <span class="text-[15px] font-bold">Pagamento protegido</span>
        <span class="text-[13px] leading-[1.4]">
          O valor só é liberado ao profissional depois que você confirma o serviço.
        </span>
      </div>
    </div>

    <section class="mt-3.5 flex flex-col gap-1">
      <h2 class="m-0 mb-2 text-[22px] leading-[1.15]">Perguntas frequentes</h2>
      @for (item of faq(); track item.question) {
        <div class="border-line flex flex-col gap-1.5 border-t py-4">
          <h3 class="m-0 text-[15px] leading-[1.3]">{{ item.question }}</h3>
          <p class="text-ink-muted m-0 text-sm leading-normal">{{ item.answer }}</p>
        </div>
      }
    </section>

    <section class="bg-brand text-on-brand mt-1.5 flex flex-col gap-3 rounded-[22px] p-[22px]">
      <span class="text-accent text-[11px] font-extrabold tracking-[0.08em] uppercase">
        {{ forProfessionals.eyebrow }}
      </span>
      <h2 class="m-0 text-[22px] leading-[1.15] text-balance">{{ forProfessionals.title }}</h2>
      <p class="text-on-brand/90 m-0 text-sm leading-normal">{{ forProfessionals.text }}</p>
      <a
        zfButton="compact"
        routerLink="/atender"
        class="bg-accent text-on-accent mt-1 h-[52px] w-full rounded-[14px] text-[15px] font-extrabold"
      >
        {{ forProfessionals.button }}
      </a>
    </section>

    @if (auth.status() === 'anonymous') {
      <section class="mt-3.5 flex flex-col gap-3">
        <h2 class="text-link m-0 text-[11px] font-extrabold tracking-[0.08em] uppercase">
          {{ discover.eyebrow }}
        </h2>
        @for (link of discover.links; track link.href) {
          <a
            [routerLink]="link.href"
            class="border-line bg-surface flex min-h-21 items-center gap-3.5 rounded-[18px] border p-4"
          >
            <span
              class="flex size-12 flex-none items-center justify-center rounded-[14px]"
              [class]="tileTones[link.tone]"
            >
              <zf-icon [name]="link.icon" [size]="24" />
            </span>
            <span class="flex min-w-0 flex-1 flex-col gap-[3px]">
              <span class="text-ink text-base leading-tight font-bold">{{ link.title }}</span>
              <span class="text-ink-muted text-[13px] leading-[1.4]">{{ link.text }}</span>
            </span>
            <zf-icon name="chevron-right" class="text-field-line" [size]="22" />
          </a>
        }
      </section>
      <zf-site-footer links class="-mx-5 mt-2.5" />
    }
  `,
})
export class HomeMobile {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly catalog = inject(CatalogStore);
  protected readonly desk = inject(RequestDesk);
  protected readonly featured = computed(() => onHome(this.catalog.categories()));
  protected readonly placeholders = SERVICE_PLACEHOLDERS;
  protected readonly quotes = QUOTES;
  protected readonly faq = computed(() => homeFaq(this.catalog.cities()));
  protected readonly forProfessionals = FOR_PROFESSIONALS;
  protected readonly discover = DISCOVER;
  protected readonly tileTones = TILE_TONES;
  protected readonly tones = AVATAR_TONES;

  /** A busca ainda não existe: enviar leva a "Em breve" e não guarda o que foi digitado. */
  protected comingSoon(event: Event): void {
    event.preventDefault();
    void this.router.navigateByUrl('/em-breve');
  }
}
