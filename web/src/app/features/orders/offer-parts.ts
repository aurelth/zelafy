import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Avatar } from '../../shared/ui/avatar/avatar';
import { Chip } from '../../shared/ui/chip/chip';
import { Icon } from '../../shared/ui/icon/icon';
import { formatMoney } from '../../shared/util/money';
import { materialText } from './offer-texts';
import { Offer, ProposalTerms } from './offer.models';
import { OffersApi } from './offers.api';

/** O círculo de quem propôs: a foto de perfil, lida pela proposta, ou as iniciais. O tamanho é de quem usa. */
@Component({
  selector: 'zf-offer-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar],
  host: { class: 'block flex-none' },
  template: `<zf-avatar
    class="bg-surface-soft text-ink size-full"
    [photo]="url()"
    [name]="offer().professional"
  />`,
})
export class OfferAvatar {
  readonly order = input.required<string>();
  readonly offer = input.required<Offer>();

  private readonly api = inject(OffersApi);
  private closed = false;
  protected readonly url = signal<string | null>(null);

  constructor() {
    effect(() => {
      const { id, hasPhoto } = this.offer();
      const order = this.order();
      untracked(() => {
        if (hasPhoto && this.url() === null) {
          void this.load(order, id);
        }
      });
    });
    inject(DestroyRef).onDestroy(() => {
      this.closed = true;
      const url = this.url();
      if (url) {
        URL.revokeObjectURL(url);
      }
    });
  }

  private async load(order: string, id: string): Promise<void> {
    const photo = await this.api.photo(order, id).catch(() => null);
    if (photo !== null && !this.closed) {
      this.url.set(URL.createObjectURL(photo));
    }
  }
}

/** O valor de uma proposta e, embaixo, se ele inclui o material. */
@Component({
  selector: 'zf-price',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-none flex-col items-end gap-0.5' },
  template: `
    <span
      class="text-[22px] leading-[1.2] font-extrabold tracking-[-0.03em] whitespace-nowrap md:text-[26px]"
      >{{ money(terms().priceCents) }}</span
    >
    <span class="text-ink-muted text-[13px]">{{ material(terms()) }}</span>
  `,
})
export class Price {
  readonly terms = input.required<ProposalTerms>();
  protected readonly money = formatMoney;
  protected readonly material = materialText;
}

/** O selo verde: quem envia proposta teve os documentos conferidos pela equipe. */
@Component({
  selector: 'zf-verified-seal',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip, Icon],
  host: { class: 'flex' },
  template: `<zf-chip tone="verified" class="gap-1.5">
    <zf-icon name="shield" [size]="14" [strokeWidth]="2" />
    Documento verificado
  </zf-chip>`,
})
export class VerifiedSeal {}
