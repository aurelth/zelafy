import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { OFFER } from '../../../testing/order-fakes';
import { OPEN_DETAIL, OPEN_ORDER, PROPOSAL, sentOf } from '../../../testing/professional-fakes';
import { OffersApi } from '../orders/offers.api';
import { OpenOrdersApi } from './open-orders.api';

/** As rotas das propostas, dos dois lados. */
describe('the routes of the proposals', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('of the professional', async () => {
    const api = TestBed.inject(OpenOrdersApi);
    const root = '/api/marketplace/professional';

    const list = api.list();
    http.expectOne(`${root}/orders`).flush([OPEN_ORDER]);
    await expect(list).resolves.toEqual([OPEN_ORDER]);

    const one = api.get('o-1');
    http.expectOne(`${root}/orders/o-1`).flush(OPEN_DETAIL);
    await expect(one).resolves.toEqual(OPEN_DETAIL);

    const photo = api.photo('o-1', 2);
    const asked = http.expectOne(`${root}/orders/o-1/photos/2`);
    expect(asked.request.responseType).toBe('blob');
    asked.flush(new Blob(['jpg']));
    expect((await photo).size).toBe(3);

    const sent = api.sent();
    http.expectOne(`${root}/proposals`).flush([sentOf()]);
    await expect(sent).resolves.toEqual([sentOf()]);

    const submitted = api.submit('o-1', PROPOSAL);
    const post = http.expectOne({ method: 'POST', url: `${root}/orders/o-1/proposals` });
    expect(post.request.body).toEqual(PROPOSAL);
    post.flush(PROPOSAL);
    await expect(submitted).resolves.toEqual(PROPOSAL);

    const withdrawn = api.withdraw('p-1');
    http
      .expectOne({ method: 'POST', url: `${root}/proposals/p-1/withdrawal` })
      .flush(null, { status: 204, statusText: 'No Content' });
    await expect(withdrawn).resolves.toBeUndefined();
  });

  it('of the client', async () => {
    const api = TestBed.inject(OffersApi);
    const root = '/api/marketplace/orders/o-1/proposals';

    const list = api.list('o-1');
    http.expectOne(root).flush([OFFER]);
    await expect(list).resolves.toEqual([OFFER]);

    const one = api.get('o-1', 'p-1');
    http.expectOne(`${root}/p-1`).flush({ offer: OFFER });
    await expect(one).resolves.toEqual({ offer: OFFER });

    const photo = api.photo('o-1', 'p-1');
    http.expectOne(`${root}/p-1/photo`).flush(new Blob(['jpg']));
    expect((await photo).size).toBe(3);
  });
});
