import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { PillChecks } from '../../shared/ui/pill-checks/pill-checks';
import { OfferAvatar, Price, VerifiedSeal } from './offer-parts';
import { OfferOrder, offeredDay, proposalsText, sortOffers } from './offer-texts';
import { Offer } from './offer.models';

/** Contratar e pagar ainda não existem: "Em breve" até essa etapa. */
export const HIRE_LINK = '/em-breve';

const ORDERS: readonly { readonly value: OfferOrder; readonly label: string }[] = [
  { value: 'price', label: 'Menor preço' },
  { value: 'day', label: 'Mais cedo' },
];

/**
 * As propostas de um pedido, para comparar (desenho aprovado em 2026-12-28): o valor, o que inclui, quando e o perfil de cada
 * profissional. Sem nenhuma, diz o que esperar. As notas entram quando houver serviços concluídos.
 */
@Component({
  selector: 'zf-offer-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, OfferAvatar, PillChecks, Price, RouterLink, VerifiedSeal],
  host: { class: 'flex flex-col gap-3.5 md:gap-5' },
  template: `
    @if (offers().length === 0) {
      <section
        aria-labelledby="proposals-title"
        class="border-line bg-surface flex items-start gap-3.5 rounded-[18px] border p-5"
      >
        <span
          class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-full"
        >
          <zf-icon name="clock" [size]="22" />
        </span>
        <div class="flex flex-col gap-1">
          <h2 id="proposals-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
            Nenhuma proposta ainda
          </h2>
          <p class="text-ink-muted m-0 text-sm leading-normal">
            Quando um profissional verificado enviar uma proposta, ela aparece aqui.
          </p>
        </div>
      </section>
    } @else {
      <div class="flex flex-col gap-3">
        <h2 id="proposals-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
          {{ title() }}
        </h2>
        @if (offers().length > 1) {
          <span id="proposals-order" class="sr-only">Ordem das propostas</span>
          <zf-pill-checks
            single
            labelledBy="proposals-order"
            [options]="orders"
            [value]="[by()]"
            (valueChange)="sort($event)"
          />
        }
      </div>
      <ul
        aria-labelledby="proposals-title"
        class="m-0 flex list-none flex-col gap-3.5 p-0 md:gap-5"
      >
        @for (offer of sorted(); track offer.id) {
          <li class="border-line bg-surface flex flex-col gap-3.5 rounded-[18px] border p-4 md:p-5">
            <div class="grid grid-cols-[auto_1fr_auto] items-start gap-x-3 gap-y-3.5">
              <zf-offer-avatar
                class="size-[52px] text-base md:row-span-2"
                [order]="order()"
                [offer]="offer"
              />
              <h3 class="m-0 min-w-0 text-lg leading-[1.3] tracking-[-0.02em] break-words">
                {{ offer.professional }}
              </h3>
              <zf-price class="md:row-span-2" [terms]="offer" />
              <zf-verified-seal class="col-span-3 md:col-span-1 md:-mt-2" />
            </div>
            <p class="m-0 text-[15px] leading-normal break-words whitespace-pre-line">
              {{ offer.details }}
            </p>
            <p class="m-0 flex items-start gap-2 text-sm leading-[1.45] font-semibold">
              <zf-icon name="calendar" [size]="18" class="text-link" />
              Pode fazer {{ day(offer) }}
            </p>
            <div class="flex gap-2.5">
              <a
                zfButton="outline"
                class="h-[50px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
                [routerLink]="['/meus-pedidos', order(), 'propostas', offer.id]"
                [attr.aria-label]="'Ver perfil de ' + offer.professional"
                >Ver perfil</a
              >
              <a
                zfButton
                class="h-[50px] min-w-0 flex-1 rounded-[14px] px-0 font-extrabold"
                [routerLink]="hire"
                [attr.aria-label]="'Contratar ' + offer.professional"
                >Contratar</a
              >
            </div>
          </li>
        }
      </ul>
      <p class="text-ink-muted m-0 flex items-start gap-2 text-sm leading-[1.45]">
        <zf-icon name="lock" [size]="18" class="text-link" />
        Seu telefone e o endereço completo só aparecem para o profissional que você contratar,
        depois do pagamento.
      </p>
    }
  `,
})
export class OfferList {
  readonly order = input.required<string>();
  readonly offers = input.required<readonly Offer[]>();

  protected readonly hire = HIRE_LINK;
  protected readonly orders = ORDERS;
  protected readonly by = signal<OfferOrder>('price');
  protected readonly sorted = computed(() => sortOffers(this.offers(), this.by()));
  protected readonly title = computed(() => {
    const count = this.offers().length;
    return count === 1 ? proposalsText(count) : `${proposalsText(count)} para comparar`;
  });

  /** "ter, 5 de janeiro · manhã", no meio da frase. */
  protected day(offer: Offer): string {
    const text = offeredDay(offer);
    return text.charAt(0).toLocaleLowerCase('pt-BR') + text.slice(1);
  }

  protected sort([order]: readonly string[]): void {
    this.by.set(order as OfferOrder);
  }
}
