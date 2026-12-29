import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { Told } from '../../shared/ui/told/told';
import { ClientPage } from './client-page';
import { ListRow } from './list-row';
import { offeredDay } from './offer-texts';
import { OrderStatusChip } from './order-status-chip';
import { placeText, scheduleText, serviceText } from './order-texts';
import { OrderSummary } from './order.models';
import { OrdersApi } from './orders.api';

/** O que a página de um pedido deixa na navegação ao voltar depois de cancelar. */
export const CANCELLED_STATE = { cancelled: true } as const;

/**
 * "Meus pedidos" (desenho aprovado em 2026-12-28): os abertos, os contratados e os encerrados, do mais
 * novo para o mais antigo, e o atalho para pedir de novo.
 */
@Component({
  selector: 'zf-my-orders-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, ClientPage, Icon, ListRow, Notice, OrderStatusChip, RouterLink, Told],
  host: { class: 'block' },
  template: `
    <zf-client-page>
      <div class="flex flex-col gap-3.5 md:flex-row md:items-center md:justify-between md:gap-4">
        <h1 class="m-0 flex min-h-[46px] items-center text-[22px] leading-[1.15] md:text-4xl">
          Meus pedidos
        </h1>
        @if (orders()?.length !== 0) {
          <a
            zfButton
            routerLink="/pedir"
            class="gap-2 rounded-[14px] font-extrabold md:h-[50px] md:w-auto md:px-5"
          >
            <zf-icon name="plus" [strokeWidth]="2.4" />
            Pedir orçamentos
          </a>
        }
      </div>
      @if (cancelled) {
        <zf-told>Pedido cancelado.</zf-told>
      }
      @if (orders(); as all) {
        @for (group of groups(); track group.title) {
          <section [attr.aria-label]="group.title" class="flex flex-col gap-3.5">
            <h2 class="m-0 mt-2 text-base tracking-[-0.02em]">{{ group.title }}</h2>
            @for (order of group.orders; track order.id) {
              <zf-list-row
                [link]="['/meus-pedidos', order.id]"
                [icon]="order.service.icon"
                [title]="service(order.service)"
                [place]="place(order)"
                [detail]="detail(order)"
                [ended]="order.status === 'cancelled'"
              >
                <zf-order-status-chip [status]="order.status" [proposals]="order.proposals" />
              </zf-list-row>
            }
          </section>
        }
        @if (all.length === 0) {
          <section
            aria-labelledby="no-orders"
            class="border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-5"
          >
            <div class="flex flex-col items-center gap-2.5 py-4 text-center">
              <span
                class="bg-surface-soft text-link flex size-16 items-center justify-center rounded-full"
              >
                <zf-icon name="orders" [size]="30" />
              </span>
              <h2 id="no-orders" class="m-0 mt-1.5 text-xl leading-[1.3] tracking-[-0.02em]">
                Você ainda não fez nenhum pedido
              </h2>
              <p class="text-ink-muted m-0 max-w-[380px] text-[15px] leading-normal">
                Conte o que precisa e receba propostas de profissionais verificados da sua cidade.
              </p>
            </div>
            <a zfButton routerLink="/pedir" class="h-14 font-extrabold"> Pedir orçamentos </a>
          </section>
        }
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar os seus pedidos agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </zf-client-page>
  `,
})
export class MyOrdersPage {
  private readonly api = inject(OrdersApi);

  protected readonly service = serviceText;
  protected readonly place = placeText;
  /** Acabou de cancelar um pedido e voltou para cá. */
  protected readonly cancelled =
    inject(Router).currentNavigation()?.extras.state?.['cancelled'] === true;

  protected readonly orders = signal<readonly OrderSummary[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly groups = computed(() => {
    const orders = this.orders() ?? [];
    return [
      { title: 'Abertos', statuses: ['open', 'paying'] },
      { title: 'Contratados', statuses: ['hired'] },
      { title: 'Encerrados', statuses: ['cancelled'] },
    ]
      .map(({ title, statuses }) => ({
        title,
        orders: orders.filter(({ status }) => statuses.includes(status)),
      }))
      .filter((group) => group.orders.length > 0);
  });

  constructor() {
    void this.load();
  }

  /** Quando o cliente quer; depois de contratar, quem vem e quando. */
  protected detail({ hired, schedule }: OrderSummary): string {
    return hired ? `${hired.professional} · ${offeredDay(hired)}` : scheduleText(schedule);
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      this.orders.set(await this.api.list());
    } catch {
      this.failed.set(true);
    }
  }
}
