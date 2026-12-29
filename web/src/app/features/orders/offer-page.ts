import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { TagList } from '../../shared/ui/tag-list/tag-list';
import { cityTags, serviceTags } from '../profile/professional-tags';
import { ClientPage } from './client-page';
import { OfferAvatar, Price, VerifiedSeal } from './offer-parts';
import { offeredDay } from './offer-texts';
import { OfferProfile } from './offer.models';
import { OffersApi } from './offers.api';

/**
 * O perfil de quem enviou uma proposta (desenho aprovado em 2026-12-28). Só o cliente que a recebeu chega aqui; se ela não
 * existe mais (foi retirada, o dia passou), a página volta ao pedido.
 */
@Component({
  selector: 'zf-offer-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    ClientPage,
    Icon,
    Notice,
    OfferAvatar,
    Price,
    RouterLink,
    TagList,
    VerifiedSeal,
  ],
  host: { class: 'block' },
  template: `
    <zf-client-page>
      <a
        [routerLink]="back"
        class="text-ink-muted hover:text-ink hidden min-h-11 items-center gap-1.5 self-start text-sm font-bold md:inline-flex"
      >
        <zf-icon name="chevron-left" [size]="18" />
        {{ label() }}
      </a>
      <div class="flex min-h-[46px] items-center gap-3 md:hidden">
        <a zfButton="square" [routerLink]="back" [attr.aria-label]="'Voltar para ' + label()">
          <zf-icon name="chevron-left" />
        </a>
        <span class="text-[22px] leading-[1.15] font-extrabold tracking-[-0.03em]"
          >Perfil do profissional</span
        >
      </div>
      @if (profile(); as it) {
        <section
          aria-label="Quem é"
          class="border-line bg-surface flex items-center gap-3 rounded-[18px] border p-4 md:gap-4 md:p-5"
        >
          <zf-offer-avatar class="size-[72px] text-2xl" [order]="order" [offer]="it.offer" />
          <div class="flex min-w-0 flex-col gap-1.5">
            <h1 class="m-0 text-[22px] leading-[1.2] break-words md:text-[26px]">
              {{ it.offer.professional }}
            </h1>
            <zf-verified-seal />
          </div>
        </section>
        @if (it.about) {
          <section class="flex flex-col gap-2">
            <h2 [class]="title">Sobre</h2>
            <p class="m-0 text-base leading-[1.55] break-words whitespace-pre-line">
              {{ it.about }}
            </p>
          </section>
        }
        <section class="flex flex-col gap-2">
          <h2 [class]="title">Serviços</h2>
          <zf-tag-list [tags]="services()" />
        </section>
        <section class="flex flex-col gap-2">
          <h2 [class]="title">Cidades que atende</h2>
          <zf-tag-list [tags]="cities()" />
        </section>
        <section class="flex flex-col gap-1">
          <h2 [class]="title">Avaliações</h2>
          <p class="text-ink-muted m-0 text-[15px] leading-normal">
            Ainda não há avaliações. Elas vêm só de clientes que contrataram e concluíram o serviço
            pelo Zelafy.
          </p>
        </section>
        <section
          aria-labelledby="offer-title"
          class="border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-5"
        >
          <div class="flex items-center justify-between gap-3">
            <div class="flex min-w-0 flex-col gap-0.5">
              <h2 id="offer-title" [class]="title">
                {{ it.hired ? 'A proposta que você contratou' : 'Proposta para o seu pedido' }}
              </h2>
              <span class="text-ink-muted text-sm">{{ day(it.offer) }}</span>
            </div>
            <zf-price [terms]="it.offer" />
          </div>
          @if (!it.hired) {
            <a zfButton class="h-14 font-extrabold" [routerLink]="[back, 'contratar', it.offer.id]"
              >Contratar</a
            >
          }
        </section>
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar o perfil agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </zf-client-page>
  `,
})
export class OfferPage {
  private readonly api = inject(OffersApi);
  private readonly router = inject(Router);
  private readonly catalog = inject(CatalogStore);
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;

  protected readonly order = this.params.get('id') ?? '';
  protected readonly back = `/meus-pedidos/${this.order}`;
  protected readonly title = 'm-0 text-lg leading-[1.3] tracking-[-0.02em]';
  protected readonly day = offeredDay;
  protected readonly profile = signal<OfferProfile | null>(null);
  protected readonly failed = signal(false);
  protected readonly label = computed(() => (this.profile()?.hired ? 'O seu pedido' : 'Propostas'));
  protected readonly services = computed(() =>
    serviceTags(this.catalog.categories(), this.profile()?.services ?? []),
  );
  protected readonly cities = computed(() =>
    cityTags(this.catalog.cities(), this.profile()?.cities ?? []),
  );

  constructor() {
    void this.catalog.load();
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      this.profile.set(await this.api.get(this.order, this.params.get('proposta') ?? ''));
    } catch (error: unknown) {
      if (toProblem(error).status === 404) {
        await this.router.navigateByUrl(this.back, { replaceUrl: true });
      } else {
        this.failed.set(true);
      }
    }
  }
}
