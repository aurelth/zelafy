import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { Avatar } from '../../shared/ui/avatar/avatar';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { Overlay } from '../../shared/ui/overlay/overlay';
import { Price } from '../orders/offer-parts';
import { offeredDay } from '../orders/offer-texts';
import { OrderFacts } from '../orders/order-facts';
import { orderRows, placeText, serviceText } from '../orders/order-texts';
import { InfoCard } from './info-card';
import { OpenOrderDetail, Proposal } from './open-order.models';
import { OpenOrdersApi } from './open-orders.api';
import { SENT_TAB, WITHDRAWN_STATE } from './panel-page';
import { PanelStore } from './panel.store';
import { ProfessionalShell } from './professional-shell';
import { ProposalForm } from './proposal-form';
import { ProposalStatusChip } from './proposal-status-chip';

const PANEL = '/painel';

/**
 * Um pedido aberto pelo profissional (desenho aprovado em 2026-12-28): o que o cliente pediu, sem o endereço completo nem o
 * celular, e o formulário da proposta; depois de enviada, a proposta no lugar dele, com "Retirar proposta". Um pedido que
 * não é para ele volta ao painel.
 */
@Component({
  selector: 'zf-open-order-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Avatar,
    Button,
    Icon,
    InfoCard,
    Notice,
    OrderFacts,
    Overlay,
    Price,
    ProfessionalShell,
    ProposalForm,
    ProposalStatusChip,
    RouterLink,
  ],
  template: `
    <zf-professional-shell>
      <div class="flex items-center gap-3 md:flex-col md:items-start md:gap-3">
        <a
          zfButton="square"
          routerLink="/painel"
          [queryParams]="back().params"
          [attr.aria-label]="'Voltar para ' + back().label"
          class="md:hidden"
        >
          <zf-icon name="chevron-left" />
        </a>
        <a
          routerLink="/painel"
          [queryParams]="back().params"
          class="text-ink-muted hover:text-ink hidden min-h-11 items-center gap-1.5 text-sm font-bold md:inline-flex"
        >
          <zf-icon name="chevron-left" [size]="18" />
          {{ back().label }}
        </a>
        <h1 class="m-0 min-w-0 text-[22px] leading-[1.15] break-words md:text-4xl md:leading-[1.1]">
          {{ title() }}
        </h1>
      </div>
      @if (closed()) {
        <zf-info-card icon="alert" title="Este pedido não está mais aberto">
          O cliente cancelou o pedido, ou a data que ele queria já passou. Nada foi enviado.
          <a action zfButton routerLink="/painel" class="h-[54px] font-extrabold"
            >Ver pedidos novos</a
          >
        </zf-info-card>
      } @else if (order(); as it) {
        @if (it.proposal; as mine) {
          @if (justSent()) {
            <p
              role="status"
              class="bg-verified text-on-verified m-0 rounded-xl px-3.5 py-3 text-sm leading-[1.45] font-semibold"
            >
              Proposta enviada. O cliente já pode ver.
            </p>
          }
          <section
            aria-labelledby="proposal-title"
            class="border-line bg-surface rounded-[18px] border p-5"
          >
            <div class="flex items-start justify-between gap-3 pb-4">
              <div class="flex flex-col gap-2">
                <zf-proposal-status-chip [status]="mine.status" />
                <h2 id="proposal-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
                  A sua proposta
                </h2>
              </div>
              <zf-price [terms]="mine" />
            </div>
            <zf-order-facts [rows]="terms(mine)" />
          </section>
          @if (mine.status !== 'order-cancelled') {
            <button
              type="button"
              zfButton="outline"
              class="text-danger h-[54px] w-full rounded-[14px] text-base"
              (click)="asking.set(true)"
            >
              Retirar proposta
            </button>
            <p class="text-ink-muted m-0 text-[13px] leading-normal">
              Para mudar o valor ou a data, retire esta e envie outra.
            </p>
          }
        }
        <section aria-label="O pedido" class="border-line bg-surface rounded-[18px] border p-5">
          <div class="flex items-center gap-3.5 pb-4">
            <zf-avatar class="bg-surface-soft text-ink size-[52px] text-base" [name]="it.client" />
            <div class="flex min-w-0 flex-col gap-0.5">
              <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em] break-words">
                {{ service() }}
              </h2>
              <span class="text-ink-muted text-sm leading-[1.45]"
                >{{ it.client }} · {{ place(it) }}</span
              >
            </div>
          </div>
          <zf-order-facts [rows]="rows()" [photos]="it.photos" [readPhoto]="readPhoto" />
        </section>
        @if (!it.proposal) {
          <zf-proposal-form [order]="it" (sent)="onSent($event)" (outdated)="load()" />
        }
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar o pedido agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </zf-professional-shell>

    @if (asking()) {
      <zf-overlay labelledBy="withdraw-title" (dismissed)="keep()">
        <h2 id="withdraw-title" class="m-0 text-[22px] leading-[1.2] tracking-[-0.02em]">
          Retirar esta proposta?
        </h2>
        <p class="text-ink-muted m-0 text-[15px] leading-normal">
          O cliente deixa de ver a sua proposta. Enquanto o pedido estiver aberto, você pode enviar
          outra.
        </p>
        @if (withdrawFailed()) {
          <zf-notice kind="error"
            >Não conseguimos retirar agora. Confira sua conexão e tente de novo.</zf-notice
          >
        }
        <div class="flex gap-2.5">
          <button
            type="button"
            zfButton="outline"
            class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
            (click)="keep()"
          >
            Manter
          </button>
          <button
            type="button"
            zfButton
            class="bg-remove text-on-remove min-w-0 flex-1 px-0 font-extrabold"
            [attr.aria-busy]="busy() ? 'true' : null"
            (click)="withdraw()"
          >
            Retirar proposta
          </button>
        </div>
      </zf-overlay>
    }
  `,
})
export class OpenOrderPage {
  private readonly api = inject(OpenOrdersApi);
  private readonly panel = inject(PanelStore);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly place = placeText;
  protected readonly order = signal<OpenOrderDetail | null>(null);
  protected readonly failed = signal(false);
  /** O pedido deixou de receber propostas. */
  protected readonly closed = signal(false);
  protected readonly justSent = signal(false);
  protected readonly asking = signal(false);
  protected readonly busy = signal(false);
  protected readonly withdrawFailed = signal(false);

  protected readonly service = computed(() => {
    const order = this.order();
    return order ? serviceText(order.service) : '';
  });
  protected readonly quoted = computed(() => !this.closed() && !!this.order()?.proposal);
  protected readonly title = computed(() => (this.quoted() ? this.service() : 'Enviar proposta'));
  protected readonly back = computed(() =>
    this.quoted()
      ? { label: 'Propostas enviadas', params: SENT_TAB }
      : { label: 'Pedidos novos', params: {} },
  );
  protected readonly rows = computed(() => {
    const order = this.order();
    return order ? orderRows(order, null) : [];
  });
  protected readonly readPhoto = (position: number): Promise<Blob> =>
    this.api.photo(this.id, position);

  constructor() {
    const auth = inject(AuthStore);
    if (!auth.user()) {
      void auth.loadUser();
    }
    void this.panel.load();
    void this.load();
  }

  protected terms(proposal: Proposal) {
    return [
      { name: 'O que está incluso', text: proposal.details },
      { name: 'Quando você pode fazer', text: offeredDay(proposal) },
    ];
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      this.order.set(await this.api.get(this.id));
    } catch (error: unknown) {
      const { code, status } = toProblem(error);
      if (code === ProblemCodes.proposalOrderClosed) {
        this.closed.set(true);
        void this.panel.load();
      } else if (status === 404 || code === ProblemCodes.professionalNotVerified) {
        await this.router.navigateByUrl(PANEL, { replaceUrl: true });
      } else {
        this.failed.set(true);
      }
    }
  }

  protected onSent(proposal: Proposal): void {
    this.order.update((order) => order && { ...order, proposal });
    this.justSent.set(true);
    // O formulário comprido deu lugar à proposta: a página volta ao topo.
    window.scrollTo({ top: 0 });
    void this.panel.load();
  }

  protected keep(): void {
    this.asking.set(false);
    this.withdrawFailed.set(false);
  }

  protected async withdraw(): Promise<void> {
    const proposal = this.order()?.proposal;
    if (this.busy() || !proposal) {
      return;
    }
    this.busy.set(true);
    this.withdrawFailed.set(false);
    try {
      await this.api.withdraw(proposal.id);
      await this.router.navigate([PANEL], { queryParams: SENT_TAB, state: WITHDRAWN_STATE });
    } catch {
      this.withdrawFailed.set(true);
    } finally {
      this.busy.set(false);
    }
  }
}
