import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdminAccessApi } from './admin-access.api';

describe('AdminAccessApi', () => {
  let api: AdminAccessApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(AdminAccessApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('asks the server with a GET and no body, and is done when it answers 204', async () => {
    const asked = api.check();

    const request = http.expectOne('/api/admin/access');
    expect(request.request.method).toBe('GET');
    request.flush(null, { status: 204, statusText: 'No Content' });

    await expect(asked).resolves.toBeDefined();
  });

  it('fails with the answer of the server when the person is not an admin', async () => {
    const asked = api.check();

    http.expectOne('/api/admin/access').flush(null, { status: 403, statusText: 'Forbidden' });

    await expect(asked).rejects.toMatchObject({ status: 403 });
  });
});
