import { jest } from '@jest/globals';
import { Provider } from '@angular/core';
import { CatalogQuestion } from '../app/core/catalog/catalog.models';
import { Offer } from '../app/features/orders/offer.models';
import { OffersApi } from '../app/features/orders/offers.api';
import { Order, OrderQuestions, OrderSummary } from '../app/features/orders/order.models';
import { OrdersApi } from '../app/features/orders/orders.api';

const question = (change: Partial<CatalogQuestion>): CatalogQuestion => ({
  id: 'q-need',
  text: 'O que você precisa?',
  kind: 'one',
  required: true,
  options: ['Instalar', 'Trocar'],
  ...change,
});

/** Uma pergunta de cada tipo; as duas últimas são opcionais. */
export const QUESTIONS: OrderQuestions = {
  own: [
    question({}),
    question({ id: 'q-many', text: 'Quais cômodos?', kind: 'many', options: ['Sala', 'Quarto'] }),
    question({ id: 'q-number', text: 'Quantos?', kind: 'number', options: [] }),
    question({ id: 'q-text', text: 'Qual é a marca?', kind: 'text', options: [], required: false }),
  ],
  common: [question({ id: 'q-home', text: 'Como é o imóvel?', options: ['Casa', 'Apartamento'] })],
};

/** Um pedido aberto, com duas fotos, marcado para 5 de janeiro. */
export const ORDER: Order = {
  id: 'o-1',
  status: 'open',
  service: { category: 'Elétrica', service: 'Chuveiro', icon: 'bolt' },
  answers: [
    { question: 'O que você precisa?', values: ['Trocar'], common: false },
    { question: 'Quais cômodos?', values: ['Sala', 'Quarto'], common: false },
    { question: 'Como é o imóvel?', values: ['Apartamento'], common: true },
  ],
  address: {
    postalCode: '89010100',
    street: 'Rua XV de Novembro',
    number: '120',
    complement: 'Apto 302',
    neighborhood: 'Centro',
    city: 'Blumenau',
    state: 'SC',
  },
  description: 'O chuveiro parou de esquentar.',
  schedule: { timing: 'date', date: '2027-01-05', period: 'any' },
  photos: 2,
  createdAt: '2026-12-28T19:20:00Z',
  cancelledAt: null,
};

export const summaryOf = (change: Partial<OrderSummary> = {}): OrderSummary => ({
  id: ORDER.id,
  status: ORDER.status,
  service: ORDER.service,
  neighborhood: 'Centro',
  city: 'Blumenau',
  state: 'SC',
  schedule: ORDER.schedule,
  proposals: 0,
  createdAt: ORDER.createdAt,
  ...change,
});

export type OrdersFake = { readonly [K in keyof OrdersApi]: jest.Mock<OrdersApi[K]> } & {
  readonly provider: Provider;
};

/** O OrdersApi trocado por um falso: tudo dá certo, até o teste dizer o contrário. */
export function fakeOrdersApi(): OrdersFake {
  const api = {
    questions: jest.fn<OrdersApi['questions']>((service) =>
      Promise.resolve(service === null ? { ...QUESTIONS, own: [] } : QUESTIONS),
    ),
    submit: jest.fn<OrdersApi['submit']>().mockResolvedValue(ORDER),
    list: jest.fn<OrdersApi['list']>().mockResolvedValue([summaryOf()]),
    get: jest.fn<OrdersApi['get']>().mockResolvedValue(ORDER),
    cancel: jest.fn<OrdersApi['cancel']>().mockResolvedValue({ ...ORDER, status: 'cancelled' }),
    photo: jest.fn<OrdersApi['photo']>().mockResolvedValue(new Blob(['jpg'])),
  };
  return { ...api, provider: { provide: OrdersApi, useValue: api } };
}

/** Uma proposta de R$ 210,00 com material, para a manhã de 5 de janeiro. */
export const OFFER: Offer = {
  id: 'p-1',
  professional: 'Rafael P.',
  hasPhoto: false,
  priceCents: 21_000,
  includesMaterial: true,
  details: 'Chuveiro novo, troca e teste.',
  date: '2027-01-05',
  period: 'morning',
  createdAt: '2026-12-28T20:00:00Z',
};

export type OffersFake = { readonly [K in keyof OffersApi]: jest.Mock<OffersApi[K]> } & {
  readonly provider: Provider;
};

export function fakeOffersApi(): OffersFake {
  const api = {
    list: jest.fn<OffersApi['list']>().mockResolvedValue([]),
    get: jest.fn<OffersApi['get']>().mockResolvedValue({
      offer: OFFER,
      about: 'Eletricista há 12 anos.',
      services: ['electrical-shower'],
      cities: ['blumenau', 'itajai'],
    }),
    photo: jest.fn<OffersApi['photo']>().mockResolvedValue(new Blob(['jpg'])),
  };
  return { ...api, provider: { provide: OffersApi, useValue: api } };
}
