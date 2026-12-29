import { CalendarDay } from '../../shared/util/calendar-day';
import { HireParty } from '../orders/hire.models';
import { DayPeriod, OrderAddress, OrderAnswer, OrderService } from '../orders/order.models';

export type JobStatus = 'hired' | 'cancelled';

/** Uma linha de "Serviços contratados". */
export interface JobSummary {
  readonly id: string;
  readonly status: JobStatus;
  readonly cancelledBy: HireParty | null;
  readonly service: OrderService;
  readonly neighborhood: string;
  readonly city: string;
  readonly state: string;
  readonly date: CalendarDay;
  readonly period: DayPeriod;
  readonly amountCents: number;
}

/** O serviço contratado, como o profissional o vê. */
export interface Job {
  readonly summary: JobSummary;
  readonly client: string;
  /** O que só aparece depois do pagamento; nulo se o serviço foi cancelado. */
  readonly contact: { readonly phone: string | null; readonly address: OrderAddress } | null;
  readonly answers: readonly OrderAnswer[];
  readonly description: string;
  readonly photos: number;
  readonly includesMaterial: boolean;
  /** O que ficou combinado na proposta. */
  readonly details: string;
  /** A parte do Zelafy, já dentro do valor. */
  readonly feeCents: number;
  readonly hiredAt: string;
  readonly cancelledAt: string | null;
}
