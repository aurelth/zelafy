import { jest } from '@jest/globals';
import { Provider } from '@angular/core';
import { ProfessionalProfileApi } from '../app/features/atender/professional-profile.api';
import {
  ProfessionalProfile,
  VerificationStatus,
} from '../app/features/atender/professional-profile.models';
import {
  OpenOrder,
  OpenOrderDetail,
  Proposal,
  SentProposal,
} from '../app/features/professional/open-order.models';
import { OpenOrdersApi } from '../app/features/professional/open-orders.api';
import { OFFER, ORDER } from './order-fakes';

export const professionalProfile = (
  status: VerificationStatus = 'approved',
): ProfessionalProfile => ({
  services: ['electrical-shower'],
  cities: ['blumenau', 'itajai'],
  about: '',
  updatedAt: '2026-12-16T12:00:00Z',
  verification: { status, note: '', documents: [] },
});

export const OPEN_ORDER: OpenOrder = {
  id: ORDER.id,
  service: ORDER.service,
  neighborhood: 'Centro',
  city: 'Blumenau',
  state: 'SC',
  schedule: ORDER.schedule,
  photos: 2,
  createdAt: ORDER.createdAt,
};

export const OPEN_DETAIL: OpenOrderDetail = {
  ...OPEN_ORDER,
  client: 'Marina S.',
  answers: ORDER.answers,
  description: ORDER.description,
  proposal: null,
};

export const PROPOSAL: Proposal = {
  id: 'p-1',
  status: 'sent',
  priceCents: OFFER.priceCents,
  includesMaterial: OFFER.includesMaterial,
  details: OFFER.details,
  date: OFFER.date,
  period: OFFER.period,
  createdAt: OFFER.createdAt,
};

export const sentOf = (change: Partial<Proposal> = {}): SentProposal => ({
  orderId: ORDER.id,
  service: ORDER.service,
  neighborhood: 'Centro',
  city: 'Blumenau',
  state: 'SC',
  proposal: { ...PROPOSAL, ...change },
});

export type OpenOrdersFake = {
  readonly [K in keyof OpenOrdersApi]: jest.Mock<OpenOrdersApi[K]>;
} & {
  readonly profile: jest.Mock<ProfessionalProfileApi['get']>;
  readonly providers: readonly Provider[];
};

/** O lado do profissional aprovado, com um pedido novo e nenhuma proposta. */
export function fakeOpenOrdersApi(): OpenOrdersFake {
  const api = {
    list: jest.fn<OpenOrdersApi['list']>().mockResolvedValue([OPEN_ORDER]),
    get: jest.fn<OpenOrdersApi['get']>().mockResolvedValue(OPEN_DETAIL),
    photo: jest.fn<OpenOrdersApi['photo']>().mockResolvedValue(new Blob(['jpg'])),
    sent: jest.fn<OpenOrdersApi['sent']>().mockResolvedValue([]),
    submit: jest.fn<OpenOrdersApi['submit']>().mockResolvedValue(PROPOSAL),
    withdraw: jest.fn<OpenOrdersApi['withdraw']>().mockResolvedValue(undefined),
  };
  const profile = jest.fn<ProfessionalProfileApi['get']>().mockResolvedValue(professionalProfile());
  return {
    ...api,
    profile,
    providers: [
      { provide: OpenOrdersApi, useValue: api },
      { provide: ProfessionalProfileApi, useValue: { get: profile } },
    ],
  };
}
