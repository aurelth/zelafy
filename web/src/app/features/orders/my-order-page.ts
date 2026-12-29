import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Confirm } from '../../shared/ui/confirm/confirm';
import { InfoCard } from '../../shared/ui/info-card/info-card';
import { Notice } from '../../shared/ui/notice/notice';
import { Told } from '../../shared/ui/told/told';
import { dayAndMonth } from '../../shared/util/calendar-day';
import { firstName } from '../../shared/util/person';
import { ClientPage } from './client-page';
import { Hire } from './hire.models';
import { refundText } from './hire-texts';
import { HiredOrder } from './hired-order';
import { CANCELLED_STATE } from './my-orders-page';
import { OfferList } from './offer-list';
import { offeredDay } from './offer-texts';
import { Offer } from './offer.models';
import { OffersApi } from './offers.api';
import { OrderFacts } from './order-facts';
import { OrderStatusChip } from './order-status-chip';
import { addressText, hourText, momentText, orderRows, serviceText } from './order-texts';
import { Order } from './order.models';
import { OrdersApi } from './orders.api';
import { PageTop } from './page-top';

const LIST = '/meus-pedidos';

/**
 * Um pedido aberto em "Meus pedidos" (desenho aprovado em 2026-12-28): o estado, as propostas para comparar ou quem foi
 * contratado, tudo o que a pessoa respondeu e "Cancelar pedido", com confirmação. Um pedido que não existe ou é de outra pessoa volta à lista.
 */
@Component({
  selector: 'zf-my-order-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    ClientPage,
    Confirm,
    HiredOrder,
    InfoCard,
    NgTemplateOutlet,
    Notice,
    OfferList,
    OrderFacts,
    OrderStatusChip,
    PageTop,
    RouterLink,
    Told,
  ],
  host: { class: 'block' },
  template: `
    <zf-client-page>
      <zf-page-top
        back="/meus-pedidos"
        label="Meus pedidos"
        [title]="title()"
        [text]="order() ? moments() : null"
      >
        @if (order(); as it) {
          <zf-order-status-chip
            class="md:order-1"
            [status]="it.status"
            [proposals]="offers()?.length ?? 0"
          />
        }
      </zf-page-top>
      @if (order(); as it) {
        @if (it.hire; as hire) {
          @if (it.status === 'hired') {
            @if (paid) {
              <zf-told tone="verified">
                Pagamento aprovado. {{ first(hire) }} foi avisado e vai no dia {{ day(hire) }}.
              </zf-told>
            }
            <zf-hired-order [order]="it.id" [hire]="hire" (cancelled)="load()">
              <ng-container [ngTemplateOutlet]="facts" />
            </zf-hired-order>
          } @else if (it.status === 'paying') {
            <zf-info-card icon="pay" title="Falta pagar">
              O Pix para contratar {{ hire.professional }} vale até {{ hour(hire.expiresAt) }}. Sem
              o pagamento, ninguém é avisado.
              <a
                action
                zfButton
                class="font-extrabold"
                [routerLink]="['/meus-pedidos', it.id, 'contratar', hire.proposalId]"
                >Pagar com Pix</a
              >
            </zf-info-card>
          } @else {
            <zf-info-card icon="refresh" [title]="refund(hire, it.status).title">
              {{ refund(hire, it.status).text }}
            </zf-info-card>
          }
        }
        @if (offers(); as all) {
          <zf-offer-list [order]="it.id" [offers]="all" />
        } @else if (offersFailed()) {
          <div class="flex flex-col items-start gap-3">
            <zf-notice kind="error">Não deu para carregar as propostas agora.</zf-notice>
            <button type="button" zfButton="outline" (click)="loadOffers()">Tentar de novo</button>
          </div>
        }
        @if (it.status !== 'hired') {
          <ng-container [ngTemplateOutlet]="facts" />
        }
        @if (isOpen()) {
          <button
            type="button"
            zfButton="outline"
            class="text-danger h-[54px] w-full rounded-[14px] text-base"
            (click)="asking.set(true)"
          >
            Cancelar pedido
          </button>
          <p class="text-ink-muted m-0 text-[13px] leading-normal">
            Para mudar alguma coisa, cancele e faça outro pedido.
          </p>
        } @else if (it.status === 'cancelled') {
          <a zfButton routerLink="/pedir" class="h-14 font-extrabold">Pedir orçamentos</a>
        }
        <ng-template #facts>
          <section
            aria-labelledby="order-title"
            class="border-line bg-surface rounded-[18px] border p-5"
          >
            <h2 id="order-title" class="m-0 mb-3.5 text-lg tracking-[-0.02em]">O seu pedido</h2>
            <zf-order-facts [rows]="rows()" [photos]="it.photos" [readPhoto]="readPhoto" />
          </section>
        </ng-template>
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar o pedido agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </zf-client-page>

    @if (asking()) {
      <zf-confirm
        title="Cancelar este pedido?"
        keep="Manter pedido"
        action="Cancelar pedido"
        [busy]="busy()"
        [problem]="problem()"
        (confirmed)="cancel()"
        (dismissed)="keep()"
      >
        Os profissionais deixam de ver o pedido, e não dá para abrir de novo. As fotos são apagadas.
      </zf-confirm>
    }
  `,
})
export class MyOrderPage {
  private readonly api = inject(OrdersApi);
  private readonly proposals = inject(OffersApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly order = signal<Order | null>(null);
  protected readonly failed = signal(false);
  /** As propostas de um pedido aberto; nulo enquanto não chegam. */
  protected readonly offers = signal<readonly Offer[] | null>(null);
  protected readonly offersFailed = signal(false);
  protected readonly readPhoto = (position: number): Promise<Blob> =>
    this.api.photo(this.id, position);
  protected readonly asking = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** Acabou de pagar e voltou para cá. */
  protected readonly paid = this.router.currentNavigation()?.extras.state?.['paid'] === true;
  protected readonly hour = hourText;
  protected readonly refund = refundText;

  /** Ainda recebe propostas: à espera delas, ou de um Pix. */
  protected readonly isOpen = computed(() => {
    const status = this.order()?.status;
    return status === 'open' || status === 'paying';
  });
  protected readonly title = computed(() => {
    const order = this.order();
    return order ? serviceText(order.service) : 'Seu pedido';
  });
  protected readonly moments = computed(() => {
    const order = this.order();
    if (!order) {
      return '';
    }
    const sent = `Enviado em ${momentText(order.createdAt)}`;
    return order.cancelledAt ? `${sent} · Cancelado em ${momentText(order.cancelledAt)}` : sent;
  });
  protected readonly rows = computed(() => {
    const order = this.order();
    if (!order) {
      return [];
    }
    const { hire, status } = order;
    const undone =
      status === 'cancelled' && hire
        ? [
            { name: 'Profissional', text: hire.professional },
            { name: 'Era para', text: offeredDay(hire) },
          ]
        : [];
    return [...undone, ...orderRows(order, { name: 'Onde', text: addressText(order.address) })];
  });

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      const order = await this.api.get(this.id);
      this.order.set(order);
      if (this.isOpen()) {
        void this.loadOffers();
      } else {
        this.offers.set(null);
      }
    } catch (error: unknown) {
      const { code, status } = toProblem(error);
      if (code === ProblemCodes.orderNotFound || status === 404) {
        await this.router.navigateByUrl(LIST, { replaceUrl: true });
      } else {
        this.failed.set(true);
      }
    }
  }

  protected first({ professional }: Hire): string {
    return firstName(professional) ?? 'O profissional';
  }

  protected day({ date }: Hire): string {
    return dayAndMonth(date);
  }

  protected keep(): void {
    this.asking.set(false);
    this.problem.set(null);
  }

  protected async cancel(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.api.cancel(this.id);
      await this.router.navigateByUrl(LIST, { state: CANCELLED_STATE });
    } catch {
      this.problem.set('Não conseguimos cancelar agora. Confira sua conexão e tente de novo.');
    } finally {
      this.busy.set(false);
    }
  }

  protected async loadOffers(): Promise<void> {
    this.offersFailed.set(false);
    try {
      this.offers.set(await this.proposals.list(this.id));
    } catch {
      this.offersFailed.set(true);
    }
  }
}
