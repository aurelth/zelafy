import { jest } from '@jest/globals';
import { Provider } from '@angular/core';
import { AddressApi } from '../app/core/address/address.api';
import { Address, WaitingListPlace } from '../app/core/address/address.models';

/** Um CEP de rua de uma cidade que o Zelafy atende. */
export const BLUMENAU: Address = {
  postalCode: '89010100',
  street: 'Rua XV de Novembro',
  neighborhood: 'Centro',
  city: 'Blumenau',
  state: 'SC',
  ibgeCode: 4202404,
  served: true,
};

/** O CEP único de uma cidade que o Zelafy ainda não atende: sem rua nem bairro. */
export const CHAPECO: Address = {
  postalCode: '89801000',
  street: null,
  neighborhood: null,
  city: 'Chapecó',
  state: 'SC',
  ibgeCode: 4204202,
  served: false,
};

/** A pessoa em relação à lista de espera de Chapecó. */
export const waitingPlace = (change: Partial<WaitingListPlace> = {}): WaitingListPlace => ({
  ibgeCode: CHAPECO.ibgeCode,
  city: CHAPECO.city,
  state: CHAPECO.state,
  served: false,
  joined: false,
  ...change,
});

export interface AddressFake {
  readonly provider: Provider;
  readonly find: jest.Mock<AddressApi['find']>;
  readonly waitingList: jest.Mock<AddressApi['waitingList']>;
  readonly joinWaitingList: jest.Mock<AddressApi['joinWaitingList']>;
}

/** O AddressApi trocado por um falso: o CEP de Chapecó acha Chapecó, e qualquer outro acha Blumenau. */
export function fakeAddressApi(): AddressFake {
  const find = jest.fn<AddressApi['find']>((postalCode) =>
    Promise.resolve(postalCode === CHAPECO.postalCode ? CHAPECO : BLUMENAU),
  );
  const waitingList = jest.fn<AddressApi['waitingList']>().mockResolvedValue(waitingPlace());
  const joinWaitingList = jest
    .fn<AddressApi['joinWaitingList']>()
    .mockResolvedValue(waitingPlace({ joined: true }));
  return {
    provider: { provide: AddressApi, useValue: { find, waitingList, joinWaitingList } },
    find,
    waitingList,
    joinWaitingList,
  };
}
