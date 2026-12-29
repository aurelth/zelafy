import { ProposalTerms } from '../orders/offer.models';
import { OrderAnswer, OrderSchedule, OrderService } from '../orders/order.models';

/** Um pedido que o profissional pode orçar: do endereço, só o bairro e a cidade. */
export interface OpenOrder {
  readonly id: string;
  readonly service: OrderService;
  readonly neighborhood: string;
  readonly city: string;
  readonly state: string;
  readonly schedule: OrderSchedule;
  readonly photos: number;
  readonly createdAt: string;
}

/** O pedido aberto, com a proposta que o profissional já enviou, se há. */
export interface OpenOrderDetail extends OpenOrder {
  /** O primeiro nome e a inicial do último ("Marina S."). */
  readonly client: string;
  readonly answers: readonly OrderAnswer[];
  readonly description: string;
  readonly proposal: Proposal | null;
  /** A taxa do Zelafy (100 são 1%); nula se o servidor não a tem. */
  readonly feeBasisPoints: number | null;
}

/** `expired`: o dia dela passou, e o cliente não a vê mais; `not-chosen`: ele contratou outra pessoa. */
export type ProposalStatus = 'sent' | 'expired' | 'not-chosen' | 'order-cancelled';

export interface Proposal extends ProposalTerms {
  readonly id: string;
  readonly status: ProposalStatus;
  readonly createdAt: string;
}

/** Uma linha de "Propostas enviadas". */
export interface SentProposal {
  readonly orderId: string;
  readonly service: OrderService;
  readonly neighborhood: string;
  readonly city: string;
  readonly state: string;
  readonly proposal: Proposal;
}

/** O que a tela manda. O `id` é sorteado nela: mandar o mesmo de novo não cria outra proposta. */
export interface ProposalInput extends ProposalTerms {
  readonly id: string;
}

/** Os limites da API: a tela avisa antes de mandar. */
export const PROPOSAL_LIMITS = {
  minPriceCents: 1_000,
  detailsMin: 10,
  detailsMax: 500,
  daysAhead: 90,
} as const;
