import { CalendarDay } from '../../shared/util/calendar-day';
import { Offer } from './offer.models';
import { DayPeriod, OrderAddress, OrderService } from './order.models';

export type PaymentMethod = 'pix' | 'card';
export type HireParty = 'client' | 'professional';
/** `paying` espera o Pix; `expired` é o Pix que ninguém pagou a tempo; `cancelled` foi paga e desfeita. */
export type HireStatus = 'paying' | 'paid' | 'declined' | 'expired' | 'cancelled';

/** A contratação como o cliente a vê. O nome inteiro e o telefone do profissional só vêm enquanto ela está paga. */
export interface Hire {
  readonly id: string;
  readonly proposalId: string;
  readonly status: HireStatus;
  readonly cancelledBy: HireParty | null;
  readonly method: PaymentMethod;
  readonly amountCents: number;
  readonly includesMaterial: boolean;
  readonly details: string;
  readonly date: CalendarDay;
  readonly period: DayPeriod;
  readonly professional: string;
  readonly phone: string | null;
  readonly hasPhoto: boolean;
  /** O "copia e cola", só enquanto espera o Pix. */
  readonly pixCode: string | null;
  readonly expiresAt: string;
  readonly paidAt: string | null;
  /** Até quando o cliente desfaz sozinho. */
  readonly cancellableUntil: string;
  readonly cancelledAt: string | null;
  readonly refundedAt: string | null;
  /** O pagamento é de mentira: nenhum dinheiro anda. */
  readonly simulated: boolean;
}

/** O que a pessoa confere antes de pagar. */
export interface Checkout {
  readonly offer: Offer;
  readonly service: OrderService;
  readonly address: OrderAddress;
  /** Nulo se já faltam menos de 24 horas para o serviço. */
  readonly freeCancellationUntil: string | null;
  /** Dá para pagar agora. */
  readonly available: boolean;
  readonly simulated: boolean;
}

/** Quem paga e como. O CPF e o e-mail vão para quem processa o pagamento, e o Zelafy não os guarda. */
export interface Payment {
  readonly method: PaymentMethod;
  readonly cpf: string;
  readonly email: string;
  /** O código que fica no lugar do cartão: o número nunca sai do navegador para o Zelafy. */
  readonly cardToken: string | null;
}

/** O `id` é sorteado na tela: mandar o mesmo de novo não cobra duas vezes. */
export interface HireInput extends Payment {
  readonly id: string;
  readonly proposalId: string;
}
