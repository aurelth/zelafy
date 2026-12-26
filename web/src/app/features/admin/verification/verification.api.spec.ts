import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdminVerificationApi } from './verification.api';

describe('AdminVerificationApi', () => {
  let api: AdminVerificationApi;
  let http: HttpTestingController;
  const ROUTE = '/api/admin/verifications';

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(AdminVerificationApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('asks for the list of one state with ?status= and no body', async () => {
    const queue = { counts: { inReview: 1, approved: 2, needsAdjustment: 3 }, items: [] };

    const result = api.list('needs-adjustment');

    const request = http.expectOne((req) => req.url === ROUTE);
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('status')).toBe('needs-adjustment');
    request.flush(queue);
    await expect(result).resolves.toEqual(queue);
  });

  it('reads one case by its user id', async () => {
    const result = api.get('u-1');

    const request = http.expectOne(`${ROUTE}/u-1`);
    expect(request.request.method).toBe('GET');
    request.flush({ userId: 'u-1' });
    await expect(result).resolves.toEqual({ userId: 'u-1' });
  });

  it('reads a photo as bytes, from the route of its type', async () => {
    const photo = new Blob(['x'], { type: 'image/jpeg' });

    const result = api.document('u-1', 'proof-of-address');

    const request = http.expectOne(`${ROUTE}/u-1/documents/proof-of-address`);
    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');
    request.flush(photo);
    await expect(result).resolves.toBe(photo);
  });

  it('reads the profile photo of someone as bytes, and takes it down with a DELETE', async () => {
    const photo = new Blob(['x'], { type: 'image/jpeg' });

    const read = api.personPhoto('u-1');
    const reading = http.expectOne('/api/admin/people/u-1/photo');
    expect(reading.request.method).toBe('GET');
    expect(reading.request.responseType).toBe('blob');
    reading.flush(photo);
    await expect(read).resolves.toBe(photo);

    const removed = api.takeDownPhoto('u-1');
    const removing = http.expectOne('/api/admin/people/u-1/photo');
    expect(removing.request.method).toBe('DELETE');
    removing.flush(null, { status: 204, statusText: 'No Content' });
    await expect(removed).resolves.toBeUndefined();
  });

  it('approves with an empty POST', async () => {
    const result = api.approve('u-1');

    const request = http.expectOne(`${ROUTE}/u-1/approval`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });
    await expect(result).resolves.toBeUndefined();
  });

  it('asks for an adjustment with the reason in the body', async () => {
    const result = api.requestAdjustment('u-1', 'A selfie ficou escura.');

    const request = http.expectOne(`${ROUTE}/u-1/adjustment`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ note: 'A selfie ficou escura.' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await expect(result).resolves.toBeUndefined();
  });

  it('lets the error of the API reach the screen, for it to read the code', async () => {
    const result = api.approve('u-1');

    http
      .expectOne(`${ROUTE}/u-1/approval`)
      .flush(
        { status: 409, code: 'marketplace.verification.not_in_review' },
        { status: 409, statusText: 'Conflict' },
      );

    await expect(result).rejects.toMatchObject({ status: 409 });
  });
});
