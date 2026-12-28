import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TabBar } from '../../shared/ui/tab-bar/tab-bar';
import { OrderStatusChip } from './order-status-chip';
import { placeText, scheduleText, serviceText } from './order-texts';
import { OrderSummary } from './order.models';
import { OrdersApi } from './orders.api';

/** O que a página de um pedido deixa na navegação ao voltar depois de cancelar. */
export const CANCELLED_STATE = { cancelled: true } as const;

/** "Meus pedidos" (desenho aprovado em 2026-12-28): os abertos e os encerrados, do mais novo para o mais antigo, e o atalho para pedir de novo. */
@Component({
  selector: 'zf-my-orders-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, OrderStatusChip, RouterLink, SiteFooter, SiteHeader, TabBar],
  host: {
    class: 'flex min-h-dvh flex-col pb-[calc(76px+env(safe-area-inset-bottom)+24px)] md:pb-0',
  },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[768px] flex-1 flex-col gap-3.5 px-5 pt-3 md:gap-5 md:px-6 md:pt-10 md:pb-16"
    >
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
        <p
          role="status"
          class="bg-info text-on-info m-0 rounded-xl px-3.5 py-3 text-sm font-semibold"
        >
          Pedido cancelado.
        </p>
      }
      @if (orders(); as all) {
        @for (group of groups(); track group.title) {
          <section [attr.aria-label]="group.title" class="flex flex-col gap-3.5">
            <h2 class="m-0 mt-2 text-base tracking-[-0.02em]">{{ group.title }}</h2>
            @for (order of group.orders; track order.id) {
              <a
                [routerLink]="['/meus-pedidos', order.id]"
                class="border-line bg-surface text-ink flex items-start gap-3.5 rounded-[18px] border p-[18px]"
              >
                <span
                  class="bg-surface-soft flex size-11 flex-none items-center justify-center rounded-xl"
                  [class]="order.status === 'open' ? 'text-link' : 'text-ink-muted'"
                >
                  <zf-icon [name]="order.service.icon" [size]="22" />
                </span>
                <span class="flex min-w-0 flex-1 flex-col gap-1.5">
                  <zf-order-status-chip [status]="order.status" [proposals]="order.proposals" />
                  <span
                    class="text-[17px] leading-[1.3] font-extrabold tracking-[-0.02em] break-words"
                    >{{ service(order.service) }}</span
                  >
                  <span class="text-ink-muted text-sm leading-[1.45]"
                    >{{ place(order) }}<br />{{ schedule(order.schedule) }}</span
                  >
                </span>
                <zf-icon name="chevron-right" class="text-ink-muted self-center" />
              </a>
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
    </main>
    <zf-site-footer />
    <zf-tab-bar active="pedidos" />
  `,
})
export class MyOrdersPage {
  private readonly api = inject(OrdersApi);

  protected readonly service = serviceText;
  protected readonly place = placeText;
  protected readonly schedule = scheduleText;
  /** Acabou de cancelar um pedido e voltou para cá. */
  protected readonly cancelled =
    inject(Router).currentNavigation()?.extras.state?.['cancelled'] === true;

  protected readonly orders = signal<readonly OrderSummary[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly groups = computed(() => {
    const orders = this.orders() ?? [];
    return [
      { title: 'Abertos', orders: orders.filter(({ status }) => status === 'open') },
      { title: 'Encerrados', orders: orders.filter(({ status }) => status !== 'open') },
    ].filter((group) => group.orders.length > 0);
  });

  constructor() {
    const auth = inject(AuthStore);
    if (!auth.user()) {
      void auth.loadUser();
    }
    void this.load();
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
