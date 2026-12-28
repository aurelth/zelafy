import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { Overlay } from '../../shared/ui/overlay/overlay';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TabBar } from '../../shared/ui/tab-bar/tab-bar';
import { formatPostalCode } from '../../shared/util/postal-code';
import { CANCELLED_STATE } from './my-orders-page';
import { OrderStatusChip } from './order-status-chip';
import { momentText, placeText, scheduleText, serviceText } from './order-texts';
import { Order } from './order.models';
import { OrdersApi } from './orders.api';

const LIST = '/meus-pedidos';

/**
 * Um pedido aberto em "Meus pedidos" (desenho aprovado em 2026-12-28): o estado, as propostas (ainda nenhuma), tudo o que a
 * pessoa respondeu e "Cancelar pedido", com confirmação. Um pedido que não existe ou é de outra pessoa volta à lista.
 */
@Component({
  selector: 'zf-my-order-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    Icon,
    Notice,
    OrderStatusChip,
    Overlay,
    RouterLink,
    SiteFooter,
    SiteHeader,
    TabBar,
  ],
  host: {
    class: 'flex min-h-dvh flex-col pb-[calc(76px+env(safe-area-inset-bottom)+24px)] md:pb-0',
  },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[768px] flex-1 flex-col gap-3.5 px-5 pt-3 md:gap-5 md:px-6 md:pt-10 md:pb-16"
    >
      <a
        routerLink="/meus-pedidos"
        class="text-ink-muted hover:text-ink hidden min-h-11 items-center gap-1.5 self-start text-sm font-bold md:inline-flex"
      >
        <zf-icon name="chevron-left" [size]="18" />
        Meus pedidos
      </a>
      <div class="flex flex-col gap-3.5 md:gap-2">
        <div class="flex min-h-[46px] items-center gap-3 md:order-2 md:min-h-0">
          <a
            zfButton="square"
            routerLink="/meus-pedidos"
            aria-label="Voltar para Meus pedidos"
            class="md:hidden"
          >
            <zf-icon name="chevron-left" />
          </a>
          <h1 class="m-0 min-w-0 text-[22px] leading-[1.15] break-words md:text-[32px]">
            {{ title() }}
          </h1>
        </div>
        @if (order(); as it) {
          <zf-order-status-chip class="md:order-1" [status]="it.status" />
          <span class="text-ink-muted text-sm md:order-3">{{ moments() }}</span>
        }
      </div>
      @if (order(); as it) {
        @if (it.status === 'open') {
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
        }
        <section
          aria-labelledby="order-title"
          class="border-line bg-surface rounded-[18px] border p-5"
        >
          <h2 id="order-title" class="m-0 mb-3.5 text-lg tracking-[-0.02em]">O seu pedido</h2>
          <dl class="m-0">
            @for (row of rows(); track $index) {
              <div class="border-line flex flex-col gap-0.5 border-t py-3.5 last:pb-0">
                <dt class="text-ink-muted text-[13px]">{{ row.name }}</dt>
                <dd
                  class="m-0 text-base leading-[1.45] font-semibold break-words whitespace-pre-line"
                >
                  {{ row.text }}
                </dd>
              </div>
            }
            @if (it.photos > 0) {
              <div class="border-line flex flex-col gap-2 border-t pt-3.5">
                <dt class="text-ink-muted text-[13px]">Fotos</dt>
                <dd class="m-0 flex flex-wrap gap-3">
                  @for (url of photos(); track $index; let n = $index) {
                    <span
                      class="border-line bg-surface-soft text-link flex size-[92px] items-center justify-center overflow-hidden rounded-[14px] border"
                    >
                      @if (url) {
                        <img
                          [src]="url"
                          [alt]="'Foto ' + (n + 1) + ' do pedido'"
                          class="size-full object-cover"
                        />
                      } @else {
                        <zf-icon name="image" [size]="28" />
                      }
                    </span>
                  }
                </dd>
              </div>
            }
          </dl>
        </section>
        @if (it.status === 'open') {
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
        }
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar o pedido agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </main>
    <zf-site-footer />
    <zf-tab-bar active="pedidos" />

    @if (asking()) {
      <zf-overlay labelledBy="cancel-title" (dismissed)="keep()">
        <h2 id="cancel-title" class="m-0 text-[22px] leading-[1.2] tracking-[-0.02em]">
          Cancelar este pedido?
        </h2>
        <p class="text-ink-muted m-0 text-[15px] leading-normal">
          Os profissionais deixam de ver o pedido, e não dá para abrir de novo. As fotos são
          apagadas.
        </p>
        @if (cancelFailed()) {
          <zf-notice kind="error"
            >Não conseguimos cancelar agora. Confira sua conexão e tente de novo.</zf-notice
          >
        }
        <div class="flex gap-2.5">
          <button
            type="button"
            zfButton="outline"
            class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
            (click)="keep()"
          >
            Manter pedido
          </button>
          <button
            type="button"
            zfButton
            class="bg-remove text-on-remove min-w-0 flex-1 px-0 font-extrabold"
            [attr.aria-busy]="busy() ? 'true' : null"
            (click)="cancel()"
          >
            Cancelar pedido
          </button>
        </div>
      </zf-overlay>
    }
  `,
})
export class MyOrderPage {
  private readonly api = inject(OrdersApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';
  private closed = false;

  protected readonly order = signal<Order | null>(null);
  protected readonly failed = signal(false);
  /** O endereço local de cada foto, na ordem; nulo enquanto ela não chega (ou se não chegou). */
  protected readonly photos = signal<readonly (string | null)[]>([]);
  protected readonly asking = signal(false);
  protected readonly busy = signal(false);
  protected readonly cancelFailed = signal(false);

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
  /** Na ordem em que a pessoa preencheu: as perguntas do serviço, o endereço, as de todos, a descrição e quando. */
  protected readonly rows = computed(() => {
    const order = this.order();
    if (!order) {
      return [];
    }
    const answers = (common: boolean) =>
      order.answers
        .filter((answer) => answer.common === common)
        .map(({ question, values }) => ({ name: question, text: values.join(', ') }));
    const { address } = order;
    const street = [address.street, address.number, address.complement].filter(Boolean).join(', ');
    return [
      ...answers(false),
      {
        name: 'Onde',
        text: `${street}\n${placeText(address)} · ${formatPostalCode(address.postalCode)}`,
      },
      ...answers(true),
      { name: 'Descrição', text: order.description },
      { name: 'Quando', text: scheduleText(order.schedule) },
    ];
  });

  constructor() {
    const auth = inject(AuthStore);
    if (!auth.user()) {
      void auth.loadUser();
    }
    inject(DestroyRef).onDestroy(() => {
      this.closed = true;
      this.photos().forEach((url) => {
        if (url) {
          URL.revokeObjectURL(url);
        }
      });
    });
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      const order = await this.api.get(this.id);
      this.order.set(order);
      this.loadPhotos(order.photos);
    } catch (error: unknown) {
      const { code, status } = toProblem(error);
      if (code === ProblemCodes.orderNotFound || status === 404) {
        await this.router.navigateByUrl(LIST, { replaceUrl: true });
      } else {
        this.failed.set(true);
      }
    }
  }

  protected keep(): void {
    this.asking.set(false);
    this.cancelFailed.set(false);
  }

  protected async cancel(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.cancelFailed.set(false);
    try {
      await this.api.cancel(this.id);
      await this.router.navigateByUrl(LIST, { state: CANCELLED_STATE });
    } catch {
      this.cancelFailed.set(true);
    } finally {
      this.busy.set(false);
    }
  }

  private loadPhotos(count: number): void {
    this.photos.set(Array.from({ length: count }, () => null));
    this.photos().forEach((_, index) => {
      void this.loadPhoto(index);
    });
  }

  private async loadPhoto(index: number): Promise<void> {
    const photo = await this.api.photo(this.id, index + 1).catch(() => null);
    if (photo !== null && !this.closed) {
      const url = URL.createObjectURL(photo);
      this.photos.update((urls) => urls.map((old, at) => (at === index ? url : old)));
    }
  }
}
