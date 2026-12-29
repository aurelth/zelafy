import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Confirm } from '../../shared/ui/confirm/confirm';
import { Icon } from '../../shared/ui/icon/icon';
import { formatMoney } from '../../shared/util/money';
import { firstName } from '../../shared/util/person';
import { formatPhone } from '../../shared/util/phone';
import { SUPPORT_MAILTO } from '../../shared/util/support';
import { Hire } from './hire.models';
import { HiresApi } from './hires.api';
import { OfferAvatar, VerifiedSeal } from './offer-parts';
import { offeredDay } from './offer-texts';
import { OrderFacts } from './order-facts';
import { deadlineText, momentText } from './order-texts';

/**
 * Quem foi contratado (desenho aprovado em 2026-12-28): o telefone, o que ficou combinado, o pagamento e o cancelamento, com
 * confirmação. O pedido em si vem no meio, de quem usa.
 */
@Component({
  selector: 'zf-hired-order',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Confirm, Icon, OfferAvatar, OrderFacts, RouterLink, VerifiedSeal],
  host: { class: 'flex flex-col gap-3.5 md:gap-5' },
  template: `
    <section aria-labelledby="hired-title" class="border-line bg-surface rounded-[18px] border p-5">
      <div class="flex items-center gap-3.5 pb-3.5">
        <zf-offer-avatar class="size-14 text-lg" [order]="order()" [offer]="person()" />
        <div class="flex min-w-0 flex-1 flex-col gap-1.5">
          <h2 id="hired-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em] break-words">
            {{ hire().professional }}
          </h2>
          <zf-verified-seal />
        </div>
      </div>
      <zf-order-facts [rows]="rows()" />
      <div class="mt-4 flex gap-2.5">
        @if (hire().phone; as phone) {
          <a
            zfButton
            [href]="'tel:' + phone"
            class="h-[50px] min-w-0 flex-1 gap-2 rounded-[14px] px-0 font-extrabold"
          >
            <zf-icon name="phone" [size]="18" />
            Ligar
          </a>
        }
        <a
          zfButton="outline"
          class="h-[50px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
          [routerLink]="['/meus-pedidos', order(), 'propostas', hire().proposalId]"
          >Ver perfil</a
        >
      </div>
    </section>
    <section
      aria-labelledby="paid-title"
      class="border-line bg-surface flex flex-col gap-3 rounded-[18px] border p-5"
    >
      <h2 id="paid-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">Pagamento</h2>
      <div class="flex items-center justify-between gap-3">
        <span class="text-[15px] leading-[1.45]">{{ paid() }}</span>
        <span class="text-xl font-extrabold whitespace-nowrap">{{ amount() }}</span>
      </div>
      <p class="text-ink-muted m-0 flex items-start gap-2 text-sm leading-[1.45]">
        <zf-icon name="lock" [size]="18" class="text-link" />
        Guardado no Mercado Pago até você confirmar o serviço.
      </p>
    </section>
    <ng-content />
    @if (free()) {
      <button
        type="button"
        zfButton="outline"
        class="text-danger h-[54px] w-full rounded-[14px] text-base"
        (click)="asking.set(true)"
      >
        Cancelar contratação
      </button>
    }
    <p class="text-ink-muted m-0 text-[13px] leading-normal">
      {{
        free()
          ? 'Grátis até ' + deadline() + '. Depois disso,'
          : 'Faltam menos de 24 horas para o serviço. Para cancelar,'
      }}
      <a [href]="support" class="text-link font-bold underline">fale com o suporte</a>.
    </p>

    @if (asking()) {
      <zf-confirm
        stacked
        title="Cancelar a contratação?"
        action="Cancelar contratação"
        [busy]="busy()"
        [problem]="problem()"
        (confirmed)="cancel()"
        (dismissed)="keep()"
      >
        {{ first() }} é avisado, o pedido é encerrado e os {{ amount() }} voltam para você.
      </zf-confirm>
    }
  `,
})
export class HiredOrder {
  private readonly api = inject(HiresApi);

  readonly order = input.required<string>();
  readonly hire = input.required<Hire>();
  readonly cancelled = output();

  protected readonly support = SUPPORT_MAILTO;
  protected readonly asking = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** O servidor disse que passou da hora, mesmo com o relógio daqui dizendo que não. */
  private readonly late = signal(false);

  protected readonly free = computed(
    () => !this.late() && Date.now() <= Date.parse(this.hire().cancellableUntil),
  );
  protected readonly person = computed(() => {
    const { proposalId, professional, hasPhoto } = this.hire();
    return { id: proposalId, professional, hasPhoto };
  });
  protected readonly rows = computed(() => {
    const hire = this.hire();
    return [
      ...(hire.phone ? [{ name: 'Telefone', text: formatPhone(hire.phone) }] : []),
      { name: 'Quando', text: offeredDay(hire) },
      { name: 'O que está incluso', text: hire.details },
    ];
  });
  protected readonly first = computed(() => firstName(this.hire().professional));
  protected readonly amount = computed(() => formatMoney(this.hire().amountCents));
  protected readonly paid = computed(() => {
    const { method, paidAt, expiresAt } = this.hire();
    return `${method === 'pix' ? 'Pix' : 'Cartão de crédito'}, em ${momentText(paidAt ?? expiresAt)}`;
  });
  protected readonly deadline = computed(() => deadlineText(this.hire().cancellableUntil));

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
      await this.api.cancel(this.order());
      this.asking.set(false);
      this.cancelled.emit();
    } catch (error: unknown) {
      if (toProblem(error).code === ProblemCodes.hireTooLate) {
        this.late.set(true);
        this.keep();
      } else {
        this.problem.set('Não conseguimos cancelar agora. Confira sua conexão e tente de novo.');
      }
    } finally {
      this.busy.set(false);
    }
  }
}
