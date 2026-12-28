import { jest } from '@jest/globals';
import { Provider } from '@angular/core';
import { CatalogQuestion } from '../app/core/catalog/catalog.models';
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
