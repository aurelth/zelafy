import { CatalogQuestion } from '../../core/catalog/catalog.models';
import { CalendarDay } from '../../shared/util/calendar-day';
import { IconName } from '../../shared/ui/icon/icon';
import { Hire } from './hire.models';

/** Quando: o quanto antes, num dia escolhido ou em qualquer dia. */
export type OrderTiming = 'soon' | 'date' | 'flexible';
export type DayPeriod = 'morning' | 'afternoon' | 'any';
/** `paying`: aberto, com um Pix à espera do pagamento. */
export type OrderStatus = 'open' | 'paying' | 'hired' | 'cancelled';

/** O que o pedido pergunta (GET /api/marketplace/questions): o que é do serviço e o que todo serviço pergunta. */
export interface OrderQuestions {
  readonly own: readonly CatalogQuestion[];
  readonly common: readonly CatalogQuestion[];
}

/** O serviço pedido, com os nomes de quando o pedido foi feito. */
export interface OrderService {
  readonly category: string;
  readonly service: string;
  readonly icon: IconName;
}

/** Só `date` tem o dia e o período. */
export interface OrderSchedule {
  readonly timing: OrderTiming;
  readonly date: CalendarDay | null;
  readonly period: DayPeriod | null;
}

export interface Hired {
  readonly professional: string;
  readonly date: CalendarDay;
  readonly period: DayPeriod;
}

/** Uma linha de "Meus pedidos". */
export interface OrderSummary {
  readonly id: string;
  readonly status: OrderStatus;
  readonly service: OrderService;
  readonly neighborhood: string;
  readonly city: string;
  readonly state: string;
  readonly schedule: OrderSchedule;
  /** Quantas propostas há para comparar. */
  readonly proposals: number;
  /** Quem vai fazer o serviço, e quando; nulo antes de contratar. */
  readonly hired: Hired | null;
  readonly createdAt: string;
}

export interface OrderAnswer {
  readonly question: string;
  readonly values: readonly string[];
  /** A pergunta é das que todo serviço faz. */
  readonly common: boolean;
}

export interface OrderAddress {
  readonly postalCode: string;
  readonly street: string;
  readonly number: string;
  readonly complement: string;
  readonly neighborhood: string;
  readonly city: string;
  readonly state: string;
}

/** Um pedido inteiro, como quem o fez o vê. */
export interface Order {
  readonly id: string;
  readonly status: OrderStatus;
  readonly service: OrderService;
  readonly answers: readonly OrderAnswer[];
  readonly address: OrderAddress;
  readonly description: string;
  readonly schedule: OrderSchedule;
  /** Quantas fotos ele tem: cada uma abre pela posição, de 1 em diante. */
  readonly photos: number;
  readonly createdAt: string;
  readonly cancelledAt: string | null;
  /** A última contratação que interessa: à espera do pagamento, paga ou desfeita. */
  readonly hire: Hire | null;
}

/** O que a tela manda. O `id` é sorteado aqui: mandar o mesmo de novo não cria outro pedido. */
export interface OrderInput extends OrderSchedule {
  readonly id: string;
  readonly service: string;
  readonly answers: readonly { readonly questionId: string; readonly values: readonly string[] }[];
  readonly postalCode: string;
  readonly street: string | null;
  readonly neighborhood: string | null;
  readonly number: string;
  readonly complement: string;
  readonly description: string;
}

/** Os limites da API: a tela avisa antes de mandar. */
export const ORDER_LIMITS = {
  descriptionMin: 10,
  descriptionMax: 500,
  photos: 5,
  /** O lado maior de uma foto, em pontos: dá para ver o problema, e o envio fica leve. */
  photoSide: 1600,
  /** Até quantos dias à frente dá para marcar. */
  daysAhead: 90,
  numberDigits: 5,
  textMax: 100,
  houseNumberMax: 10,
  complementMax: 60,
  streetMax: 120,
} as const;
