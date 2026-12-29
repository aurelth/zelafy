import { CalendarDay } from '../../shared/util/calendar-day';
import { DayPeriod } from './order.models';

/** O que toda proposta diz, para quem a enviou e para o cliente. */
export interface ProposalTerms {
  readonly priceCents: number;
  /** O valor já inclui o material, e não só a mão de obra. */
  readonly includesMaterial: boolean;
  /** O que está incluso. */
  readonly details: string;
  readonly date: CalendarDay;
  readonly period: DayPeriod;
}

/** Uma proposta como o cliente a compara (GET /api/marketplace/orders/{id}/proposals). */
export interface Offer extends ProposalTerms {
  readonly id: string;
  /** O primeiro nome e a inicial do último ("Rafael P."). */
  readonly professional: string;
  readonly hasPhoto: boolean;
  readonly createdAt: string;
}

/** A proposta com o perfil de quem a enviou; os serviços e as cidades são códigos do catálogo. */
export interface OfferProfile {
  readonly offer: Offer;
  readonly about: string;
  readonly services: readonly string[];
  readonly cities: readonly string[];
  /** É a proposta que o cliente contratou. */
  readonly hired: boolean;
}
