import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ORDER, QUESTIONS, summaryOf } from '../../../testing/order-fakes';
import { OrderInput } from './order.models';
import { OrdersApi } from './orders.api';

describe('OrdersApi', () => {
  let api: OrdersApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(OrdersApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('asks for the questions of a service, or only for the ones of every service', async () => {
    const own = api.questions('electrical-shower');
    http.expectOne('/api/marketplace/questions?service=electrical-shower').flush(QUESTIONS);
    await expect(own).resolves.toEqual(QUESTIONS);

    const common = api.questions(null);
    http.expectOne('/api/marketplace/questions').flush({ ...QUESTIONS, own: [] });
    expect((await common).own).toEqual([]);
  });

  it('sends the order as JSON with the photos beside it, in order', async () => {
    const order = { id: 'o-1', number: '120' } as OrderInput;
    const result = api.submit(order, [new Blob(['a']), new Blob(['bb'])]);

    const { request, flush } = ((sent) => ({
      request: sent.request,
      flush: () => {
        sent.flush(ORDER);
      },
    }))(http.expectOne('/api/marketplace/orders'));
    const form = request.body as FormData;
    expect(request.method).toBe('POST');
    expect(JSON.parse(form.get('order') as string)).toEqual(order);
    expect(form.getAll('photos').map((file) => (file as File).size)).toEqual([1, 2]);
    flush();
    await expect(result).resolves.toEqual(ORDER);
  });

  it('lists, opens and cancels the orders of the person, and downloads a photo', async () => {
    const list = api.list();
    http.expectOne('/api/marketplace/orders').flush([summaryOf()]);
    await expect(list).resolves.toHaveLength(1);

    const one = api.get('o-1');
    http.expectOne('/api/marketplace/orders/o-1').flush(ORDER);
    await expect(one).resolves.toEqual(ORDER);

    const cancelled = api.cancel('o-1');
    const cancelling = http.expectOne('/api/marketplace/orders/o-1/cancellation');
    expect(cancelling.request.method).toBe('POST');
    cancelling.flush(ORDER);
    await cancelled;

    const photo = api.photo('o-1', 2);
    http.expectOne('/api/marketplace/orders/o-1/photos/2').flush(new Blob(['jpg']));
    expect((await photo).size).toBe(3);
  });
});
