import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatMoney } from '../../shared/util/money';
import { Checkout } from './hire.models';
import { OfferAvatar, VerifiedSeal } from './offer-parts';
import { offeredDay } from './offer-texts';
import { OrderFacts } from './order-facts';
import { addressText, serviceText } from './order-texts';

/** O que a pessoa confere antes de pagar: quem vem, para fazer o quê, quando, onde e por quanto. */
@Component({
  selector: 'zf-hire-summary',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [OfferAvatar, OrderFacts, VerifiedSeal],
  host: { class: 'border-line bg-surface block rounded-[18px] border p-5' },
  template: `
    <div class="flex items-start gap-3 pb-3.5">
      <zf-offer-avatar class="size-[52px] text-base" [order]="order()" [offer]="checkout().offer" />
      <div class="flex min-w-0 flex-1 flex-col gap-1.5">
        <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em] break-words">
          {{ checkout().offer.professional }}
        </h2>
        <zf-verified-seal />
      </div>
    </div>
    <zf-order-facts [rows]="rows()" />
    <div class="border-line mt-3.5 flex items-end justify-between gap-3 border-t pt-3.5">
      <div class="flex flex-col gap-0.5">
        <span class="text-base font-extrabold">Total</span>
        <span class="text-ink-muted text-[13px]">{{ material() }}</span>
      </div>
      <span
        class="text-[26px] leading-[1.1] font-extrabold tracking-[-0.03em] whitespace-nowrap md:text-3xl"
        >{{ total() }}</span
      >
    </div>
  `,
})
export class HireSummary {
  readonly order = input.required<string>();
  readonly checkout = input.required<Checkout>();

  protected readonly rows = computed(() => {
    const { service, offer, address } = this.checkout();
    return [
      { name: 'Serviço', text: serviceText(service) },
      { name: 'O que está incluso', text: offer.details },
      { name: 'Quando', text: offeredDay(offer) },
      { name: 'Onde', text: addressText(address) },
    ];
  });
  protected readonly total = computed(() => formatMoney(this.checkout().offer.priceCents));
  protected readonly material = computed(
    () =>
      `${this.checkout().offer.includesMaterial ? 'Com material' : 'Só mão de obra'}. Sem taxa a mais para você.`,
  );
}
