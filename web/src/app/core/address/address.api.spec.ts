import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BLUMENAU, CHAPECO, waitingPlace } from '../../../testing/address-fakes';
import { AddressApi } from './address.api';
import { addressLine } from './address.models';

describe('AddressApi', () => {
  let api: AddressApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(AddressApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('asks for the address with the postal code in the body, never in the URL', async () => {
    const result = api.find('89010100');

    const sent = http.expectOne('/api/marketplace/postal-code');
    expect(sent.request.method).toBe('POST');
    expect(sent.request.body).toEqual({ postalCode: '89010100' });
    sent.flush(BLUMENAU);
    await expect(result).resolves.toEqual(BLUMENAU);
  });

  it.each<[string, boolean, (a: AddressApi) => ReturnType<AddressApi['waitingList']>]>([
    ['GET', false, (a) => a.waitingList(4204202)],
    ['PUT', true, (a) => a.joinWaitingList(4204202)],
  ])('%s the waiting list of a city', async (method, joined, call) => {
    const result = call(api);

    const sent = http.expectOne('/api/marketplace/waiting-list/4204202');
    expect(sent.request.method).toBe(method);
    expect(sent.request.body).toBeNull();
    sent.flush(waitingPlace({ joined }));
    await expect(result).resolves.toEqual(waitingPlace({ joined }));
  });
});

describe('addressLine', () => {
  it('has the street, the neighborhood and the city, and leaves out what the postal code does not have', () => {
    expect(addressLine(BLUMENAU)).toBe('Rua XV de Novembro · Centro · Blumenau, SC');
    expect(addressLine({ ...BLUMENAU, neighborhood: null })).toBe(
      'Rua XV de Novembro · Blumenau, SC',
    );
    expect(addressLine(CHAPECO)).toBe('Chapecó, SC');
  });
});
