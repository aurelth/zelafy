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
import { DayField } from '../../shared/ui/day-field/day-field';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { PillChecks } from '../../shared/ui/pill-checks/pill-checks';
import { TextArea } from '../../shared/ui/text-area/text-area';
import { TextField } from '../../shared/ui/text-field/text-field';
import { CalendarDay } from '../../shared/util/calendar-day';
import { CONTACT_PROBLEM, hasContact } from '../../shared/util/contact-details';
import { feeCents } from '../../shared/util/hire-fee';
import { missingText } from '../../shared/util/missing';
import { maskMoney, moneyCents } from '../../shared/util/money';
import { MATERIALS } from '../orders/offer-texts';
import { PERIODS, scheduleText } from '../orders/order-texts';
import { DayPeriod } from '../orders/order.models';
import { OpenOrderDetail, PROPOSAL_LIMITS, Proposal } from './open-order.models';
import { NetAmount, netRows } from './net-amount';
import { OpenOrdersApi } from './open-orders.api';

const SEND_FAILED =
  'Não conseguimos enviar a sua proposta agora. Confira sua conexão e tente de novo.';

const REFUSALS: Readonly<Record<string, string>> = {
  [ProblemCodes.proposalHasContact]: CONTACT_PROBLEM,
  [ProblemCodes.proposalScheduleInvalid]: 'A data escolhida não serve mais. Escolha outra.',
  [ProblemCodes.rateLimited]:
    'Foram muitos envios seguidos. Espere alguns minutos e tente de novo.',
};

/** "A sua proposta": o valor, o material, o que inclui e quando. O que falta só vira erro depois de tocar em enviar. */
@Component({
  selector: 'zf-proposal-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, DayField, Icon, NetAmount, Notice, PillChecks, RouterLink, TextArea, TextField],
  host: { class: 'block' },
  template: `
    <form
      aria-labelledby="proposal-title"
      novalidate
      class="border-line bg-surface flex flex-col gap-5 rounded-[18px] border p-5"
      (submit)="send($event)"
    >
      <h2 id="proposal-title" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
        A sua proposta
      </h2>
      <div class="flex flex-col gap-1.5">
        <zf-text-field
          label="Valor da proposta"
          inputmode="numeric"
          autocomplete="off"
          placeholder="R$ 0,00"
          [formatter]="mask"
          [invalid]="problems().price !== null"
          [describedBy]="problems().price ? 'price-problem' : 'price-hint'"
          [(value)]="price"
        />
        <span id="price-hint" class="text-ink-muted text-[13px] leading-[1.4]"
          >O cliente vê este valor e compara as propostas.</span
        >
        @if (problems().price; as text) {
          <zf-notice id="price-problem" kind="error">{{ text }}</zf-notice>
        }
      </div>
      @if (net(); as parts) {
        <div class="flex flex-col gap-2">
          <zf-net-amount class="bg-surface-soft rounded-[14px] px-4 py-3.5" [rows]="parts" />
          <span class="text-ink-muted text-[13px] leading-[1.4]"
            >A taxa só é cobrada se o cliente contratar e o serviço for concluído.</span
          >
        </div>
      }
      <div class="flex flex-col gap-2">
        <h3 id="material-label" class="m-0 text-[15px] font-bold tracking-normal">
          O valor inclui o material?
        </h3>
        <zf-pill-checks
          single
          labelledBy="material-label"
          [describedBy]="problems().material ? 'material-problem' : null"
          [options]="materials"
          [(value)]="material"
        />
        @if (problems().material; as text) {
          <zf-notice id="material-problem" kind="error">{{ text }}</zf-notice>
        }
      </div>
      <div class="flex flex-col gap-1.5">
        <zf-text-area
          label="O que está incluso"
          placeholder="Ex.: troca do chuveiro, teste de funcionamento e limpeza do local."
          [maxlength]="limits.detailsMax"
          [invalid]="problems().details !== null"
          [describedBy]="problems().details ? 'details-problem' : null"
          [(value)]="details"
        />
        @if (problems().details; as text) {
          <zf-notice id="details-problem" kind="error">{{ text }}</zf-notice>
        }
      </div>
      <div class="flex flex-col gap-3">
        <div class="flex flex-col gap-1.5">
          <zf-day-field
            label="Quando você pode fazer"
            [daysAhead]="limits.daysAhead"
            [describedBy]="problems().date ? 'day-problem' : null"
            [(value)]="date"
          />
          <span class="text-ink-muted text-[13px] leading-[1.4]">{{ wish() }}</span>
        </div>
        @if (problems().date; as text) {
          <zf-notice id="day-problem" kind="error">{{ text }}</zf-notice>
        }
        <span id="day-period" class="sr-only">Período do dia</span>
        <zf-pill-checks
          single
          labelledBy="day-period"
          [options]="periods"
          [value]="[period()]"
          (valueChange)="choosePeriod($event)"
        />
      </div>
      <p class="text-ink-muted m-0 flex items-start gap-2 text-sm leading-[1.45]">
        <zf-icon name="lock" [size]="18" class="text-link" />
        O cliente não vê o seu telefone, e você não vê o dele, antes do pagamento.
      </p>
      @if (summary(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
      <div class="flex flex-col gap-2.5 md:flex-row">
        <button
          type="submit"
          zfButton
          class="h-14 font-extrabold md:flex-1"
          [attr.aria-busy]="busy() ? 'true' : null"
        >
          Enviar proposta
        </button>
        <a
          zfButton="outline"
          routerLink="/painel"
          class="h-[54px] rounded-[14px] text-base md:h-14 md:flex-1"
          >Cancelar</a
        >
      </div>
    </form>
  `,
})
export class ProposalForm {
  private readonly api = inject(OpenOrdersApi);
  private readonly id = crypto.randomUUID();

  readonly order = input.required<OpenOrderDetail>();
  readonly sent = output<Proposal>();
  /** O pedido mudou enquanto a pessoa escrevia (cancelado, ou já com proposta dela): a página o lê de novo. */
  readonly outdated = output();

  protected readonly limits = PROPOSAL_LIMITS;
  protected readonly materials = MATERIALS;
  protected readonly periods = PERIODS;
  protected readonly mask = maskMoney;

  protected readonly price = signal('');
  protected readonly material = signal<readonly string[]>([]);
  protected readonly details = signal('');
  protected readonly date = signal<CalendarDay | null>(null);
  protected readonly period = signal<DayPeriod>('any');
  protected readonly busy = signal(false);
  private readonly tried = signal(false);
  private readonly refusal = signal<string | null>(null);

  protected readonly wish = computed(() => {
    const { schedule } = this.order();
    switch (schedule.timing) {
      case 'soon':
        return 'O cliente quer o quanto antes.';
      case 'flexible':
        return 'O cliente é flexível com a data.';
      default:
        return `O cliente prefere ${scheduleText(schedule).toLocaleLowerCase('pt-BR')}.`;
    }
  });

  /** Quanto fica com o profissional; nulo sem um valor, ou se o servidor não disse a taxa. */
  protected readonly net = computed(() => {
    const price = moneyCents(this.price());
    const { feeBasisPoints } = this.order();
    return price < this.limits.minPriceCents || feeBasisPoints === null
      ? null
      : netRows(price, feeCents(price, feeBasisPoints));
  });

  private readonly missing = computed(() => ({
    price:
      moneyCents(this.price()) < this.limits.minPriceCents
        ? 'Digite o valor, a partir de R$ 10,00.'
        : null,
    material: this.material().length === 0 ? 'Escolha uma resposta.' : null,
    details: this.detailsProblem(),
    date: this.date() === null ? 'Escolha a data.' : null,
  }));
  protected readonly problems = computed(() =>
    this.tried() ? this.missing() : { price: null, material: null, details: null, date: null },
  );
  protected readonly summary = computed(() => {
    return missingText(Object.values(this.problems()).filter(Boolean).length) ?? this.refusal();
  });

  protected choosePeriod([period]: readonly string[]): void {
    this.period.set(period as DayPeriod);
  }

  protected async send(event: Event): Promise<void> {
    event.preventDefault();
    this.tried.set(true);
    this.refusal.set(null);
    const date = this.date();
    if (this.busy() || date === null || Object.values(this.missing()).some(Boolean)) {
      return;
    }
    this.busy.set(true);
    try {
      this.sent.emit(
        await this.api.submit(this.order().id, {
          id: this.id,
          priceCents: moneyCents(this.price()),
          includesMaterial: this.material()[0] === 'yes',
          details: this.details().trim(),
          date,
          period: this.period(),
        }),
      );
    } catch (error: unknown) {
      this.refuse(toProblem(error).code);
    } finally {
      this.busy.set(false);
    }
  }

  private refuse(code: string): void {
    if (code === ProblemCodes.proposalOrderClosed || code === ProblemCodes.proposalAlreadySent) {
      this.outdated.emit();
      return;
    }
    if (code === ProblemCodes.proposalScheduleInvalid) {
      this.date.set(null);
    }
    this.refusal.set(REFUSALS[code] ?? SEND_FAILED);
  }

  private detailsProblem(): string | null {
    if (hasContact(this.details())) {
      return CONTACT_PROBLEM;
    }
    return this.details().trim().length < this.limits.detailsMin
      ? 'Conte o que está incluso, com pelo menos 10 letras.'
      : null;
  }
}
