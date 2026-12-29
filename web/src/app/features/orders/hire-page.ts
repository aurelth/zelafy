import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { InfoCard } from '../../shared/ui/info-card/info-card';
import { Notice } from '../../shared/ui/notice/notice';
import { Told } from '../../shared/ui/told/told';
import { ClientPage } from './client-page';
import { Checkout, Hire, Payment } from './hire.models';
import { HireSummary } from './hire-summary';
import { HiresApi } from './hires.api';
import { OrdersApi } from './orders.api';
import { PageTop } from './page-top';
import { PaymentForm } from './payment-form';
import { PixPanel } from './pix-panel';

/** O que esta página deixa na navegação ao voltar ao pedido depois de pagar. */
export const PAID_STATE = { paid: true } as const;

/** De quanto em quanto tempo a tela pergunta se o Pix caiu. */
export const PIX_CHECK_MS = 4_000;

const REFUSALS: Readonly<Record<string, string>> = {
  [ProblemCodes.payerCpfInvalid]: 'Confira o CPF de quem paga.',
  [ProblemCodes.payerEmailInvalid]: 'Confira o e-mail para o comprovante.',
  [ProblemCodes.hireUnavailable]:
    'O pagamento não está disponível agora. Nada foi cobrado. Tente de novo em alguns minutos.',
  [ProblemCodes.rateLimited]:
    'Foram muitas tentativas seguidas. Espere alguns minutos e tente de novo.',
};
const PAY_FAILED =
  'Não conseguimos falar com o pagamento agora. Confira sua conexão e tente de novo: você não paga duas vezes.';

type View = 'form' | 'pix' | 'late';

/**
 * Contratar (desenho aprovado em 2026-12-28): conferir, escolher como pagar e, no Pix, esperar ele cair. Pago, a página volta
 * ao pedido, agora com o contato do profissional. Uma proposta que não vale mais também volta ao pedido.
 */
@Component({
  selector: 'zf-hire-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    ClientPage,
    HireSummary,
    InfoCard,
    Notice,
    PageTop,
    PaymentForm,
    PixPanel,
    Told,
  ],
  host: { class: 'block' },
  template: `
    <zf-client-page>
      <zf-page-top [back]="back" label="Propostas" [title]="title()" />
      @if (checkout(); as it) {
        <div class="flex flex-col gap-3.5 md:gap-5" [hidden]="view() !== 'form'">
          <zf-hire-summary [order]="order" [checkout]="it" />
          @if (!it.available) {
            <zf-info-card icon="pay" title="O pagamento não está disponível agora">
              Você ainda não consegue contratar por aqui. A proposta continua guardada: tente de
              novo mais tarde.
            </zf-info-card>
          } @else {
            @if (declined()) {
              <zf-told tone="danger">
                O banco não aprovou o pagamento. Nada foi cobrado. Confira os dados, use outro
                cartão ou pague com Pix.
              </zf-told>
            }
            <zf-payment-form
              [checkout]="it"
              [busy]="busy()"
              [refusal]="refusal()"
              (pay)="pay($event)"
              (changed)="forget()"
            />
          }
        </div>
        @if (view() === 'pix' && pix(); as hire) {
          <zf-pix-panel [hire]="hire" (back)="show('form')" (simulated)="simulate($event)" />
        }
        @if (view() === 'late') {
          <zf-info-card icon="clock" title="O código do Pix venceu">
            Nada foi cobrado. A proposta continua valendo: gere outro código ou escolha outra forma
            de pagamento.
            <div action class="flex flex-col gap-2.5">
              @if (last()) {
                <button
                  type="button"
                  zfButton
                  class="font-extrabold"
                  [attr.aria-busy]="busy() ? 'true' : null"
                  (click)="again()"
                >
                  Gerar outro código
                </button>
              }
              <button
                type="button"
                zfButton="outline"
                class="h-[54px] w-full rounded-[14px] text-base"
                (click)="show('form')"
              >
                Trocar a forma de pagamento
              </button>
            </div>
          </zf-info-card>
          @if (refusal(); as text) {
            <zf-notice kind="error">{{ text }}</zf-notice>
          }
        }
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar a proposta agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </zf-client-page>
  `,
})
export class HirePage {
  private readonly api = inject(HiresApi);
  private readonly orders = inject(OrdersApi);
  private readonly router = inject(Router);
  private readonly doc = inject(DOCUMENT);
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;
  private readonly proposal = this.params.get('proposta') ?? '';
  private open = true;
  private checking = false;
  private attempt = { id: crypto.randomUUID() as string, of: '' };

  protected readonly order = this.params.get('id') ?? '';
  protected readonly back = `/meus-pedidos/${this.order}`;
  protected readonly checkout = signal<Checkout | null>(null);
  protected readonly failed = signal(false);
  protected readonly view = signal<View>('form');
  protected readonly pix = signal<Hire | null>(null);
  protected readonly last = signal<Payment | null>(null);
  protected readonly busy = signal(false);
  protected readonly declined = signal(false);
  protected readonly refusal = signal<string | null>(null);
  protected readonly title = computed(() =>
    this.view() === 'form'
      ? `Contratar ${this.checkout()?.offer.professional ?? 'profissional'}`
      : 'Pague com Pix',
  );

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.open = false;
    });
    // Enquanto o Pix espera, a tela pergunta de tempos em tempos, e na hora em que a pessoa volta do aplicativo do banco.
    effect((onCleanup) => {
      if (this.view() !== 'pix') {
        return;
      }
      const check = (): void => {
        if (this.doc.visibilityState === 'visible') {
          void this.check();
        }
      };
      const timer = setInterval(check, PIX_CHECK_MS);
      this.doc.addEventListener('visibilitychange', check);
      onCleanup(() => {
        clearInterval(timer);
        this.doc.removeEventListener('visibilitychange', check);
      });
    });
    void this.load();
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      const [checkout, { hire }] = await Promise.all([
        this.api.checkout(this.order, this.proposal),
        this.orders.get(this.order),
      ]);
      this.checkout.set(checkout);
      if (hire?.status === 'paying' && hire.proposalId === this.proposal) {
        this.pix.set(hire);
        this.show('pix');
      }
    } catch (error: unknown) {
      if (toProblem(error).status === 404) {
        await this.leave();
      } else {
        this.failed.set(true);
      }
    }
  }

  protected show(view: View): void {
    this.view.set(view);
    window.scrollTo({ top: 0 });
  }

  protected forget(): void {
    this.declined.set(false);
    this.refusal.set(null);
  }

  protected async pay(payment: Payment): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.forget();
    this.last.set(payment);
    try {
      const id = this.attemptOf(payment);
      const hire = await this.api.pay(this.order, { ...payment, id, proposalId: this.proposal });
      // A resposta chegou: a próxima tentativa é outra, mesmo com os mesmos dados.
      this.attempt.of = '';
      await this.follow(hire);
    } catch (error: unknown) {
      await this.refuse(toProblem(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async again(): Promise<void> {
    const payment = this.last();
    if (payment) {
      await this.pay(payment);
    }
  }

  protected async simulate(paid: boolean): Promise<void> {
    try {
      await this.follow(await this.api.simulate(this.order, paid));
    } catch {
      await this.check();
    }
  }

  /** O mesmo id para os mesmos dados: sem resposta, tentar de novo não cobra duas vezes. Dados novos são outra tentativa. */
  private attemptOf(payment: Payment): string {
    const of = JSON.stringify(payment);
    if (this.attempt.of !== of) {
      this.attempt = { id: crypto.randomUUID(), of };
    }
    return this.attempt.id;
  }

  private async follow(hire: Hire): Promise<void> {
    switch (hire.status) {
      case 'paid':
        await this.leave(PAID_STATE);
        break;
      case 'paying':
        this.pix.set(hire);
        this.show('pix');
        break;
      case 'declined':
        this.declined.set(true);
        this.show('form');
        break;
      default:
        this.show('late');
    }
  }

  private async refuse({ code, status }: { code: string; status: number }): Promise<void> {
    if (status === 404 || code === ProblemCodes.orderHired) {
      await this.leave();
    } else {
      this.refusal.set(REFUSALS[code] ?? PAY_FAILED);
    }
  }

  private async check(): Promise<void> {
    if (this.checking) {
      return;
    }
    this.checking = true;
    const waiting = this.pix();
    try {
      const { status, hire } = await this.orders.get(this.order);
      if (this.open && this.view() === 'pix' && this.pix() === waiting) {
        if (status === 'hired') {
          await this.leave(PAID_STATE);
        } else if (status === 'cancelled') {
          await this.leave();
        } else if (hire?.id !== waiting?.id || hire?.status !== 'paying') {
          this.show('late');
        }
      }
    } catch {
      // Sem resposta agora: a próxima volta do relógio pergunta de novo.
    } finally {
      this.checking = false;
    }
  }

  private async leave(state?: typeof PAID_STATE): Promise<void> {
    await this.router.navigateByUrl(this.back, { replaceUrl: true, state });
  }
}
