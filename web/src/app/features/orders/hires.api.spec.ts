import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CHECKOUT, HIRE } from '../../../testing/order-fakes';
import { JOB, jobOf } from '../../../testing/professional-fakes';
import { JobsApi } from '../professional/jobs.api';
import { HireInput } from './hire.models';
import { HiresApi } from './hires.api';

/** As rotas da contratação, dos dois lados. */
describe('the routes of a hire', () => {
  let http: HttpTestingController;
  const done = { status: 204, statusText: 'No Content' };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('of the client', async () => {
    const api = TestBed.inject(HiresApi);
    const root = '/api/marketplace/orders/o-1';

    const checkout = api.checkout('o-1', 'p-1');
    http.expectOne(`${root}/proposals/p-1/checkout`).flush(CHECKOUT);
    await expect(checkout).resolves.toEqual(CHECKOUT);

    const input = { id: 'h-1', method: 'pix' } as HireInput;
    const paid = api.pay('o-1', input);
    const post = http.expectOne({ method: 'POST', url: `${root}/hires` });
    expect(post.request.body).toEqual(input);
    post.flush(HIRE);
    await expect(paid).resolves.toEqual(HIRE);

    const cancelled = api.cancel('o-1');
    http.expectOne({ method: 'POST', url: `${root}/hire/cancellation` }).flush(null, done);
    await expect(cancelled).resolves.toBeUndefined();

    const simulated = api.simulate('o-1', true);
    const simulation = http.expectOne({ method: 'POST', url: `${root}/hire/simulation` });
    expect(simulation.request.body).toEqual({ paid: true });
    simulation.flush(HIRE);
    await expect(simulated).resolves.toEqual(HIRE);
  });

  it('of the professional', async () => {
    const api = TestBed.inject(JobsApi);
    const root = '/api/marketplace/professional/jobs';

    const list = api.list();
    http.expectOne(root).flush([jobOf()]);
    await expect(list).resolves.toEqual([jobOf()]);

    const one = api.get('h-1');
    http.expectOne(`${root}/h-1`).flush(JOB);
    await expect(one).resolves.toEqual(JOB);

    const photo = api.photo('h-1', 2);
    http.expectOne(`${root}/h-1/photos/2`).flush(new Blob(['jpg']));
    expect((await photo).size).toBe(3);

    const left = api.leave('h-1');
    http.expectOne({ method: 'POST', url: `${root}/h-1/cancellation` }).flush(null, done);
    await expect(left).resolves.toBeUndefined();
  });
});
