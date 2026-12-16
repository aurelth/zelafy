import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ProfessionalProfileApi } from './professional-profile.api';

describe('ProfessionalProfileApi', () => {
  let api: ProfessionalProfileApi;
  let http: HttpTestingController;
  const URL = '/api/marketplace/professional-profile';
  const PROFILE = {
    services: ['electrical'],
    cities: ['blumenau'],
    about: 'Há 8 anos.',
    updatedAt: '2026-12-15T12:00:00Z',
    verification: { status: 'incomplete', note: '', documents: [] },
  };
  const VERIFICATION = {
    status: 'incomplete',
    note: '',
    documents: [
      { type: 'selfie', fileName: 'eu.jpg', sizeBytes: 2048, uploadedAt: '2026-12-16T12:00:00Z' },
    ],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ProfessionalProfileApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('reads the profile with a GET, with no body', async () => {
    const result = api.get();

    const request = http.expectOne(URL);
    expect(request.request.method).toBe('GET');
    request.flush(PROFILE);

    await expect(result).resolves.toEqual(PROFILE);
  });

  it('saves the profile with a PUT that carries the services, the cities and the description', async () => {
    const input = { services: ['electrical', 'painting'], cities: ['itajai'], about: '' };

    const result = api.save(input);

    const request = http.expectOne(URL);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(input);
    request.flush({ ...PROFILE, ...input });

    await expect(result).resolves.toMatchObject(input);
  });

  it('passes the refusal of the API on, for the screen to read', async () => {
    const result = api.get();

    http.expectOne(URL).flush(
      { code: 'marketplace.professional_profile.not_found' },
      {
        status: 404,
        statusText: 'Not Found',
      },
    );

    await expect(result).rejects.toMatchObject({ status: 404 });
  });

  describe('documents of the verification', () => {
    it('sends a photo with a PUT to the route of its type, as multipart with the file in the field "file"', async () => {
      const file = new File(['abc'], 'eu.jpg', { type: 'image/jpeg' });

      const result = api.uploadDocument('selfie', file);

      const request = http.expectOne(`${URL}/documents/selfie`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toBeInstanceOf(FormData);
      const sent = (request.request.body as FormData).get('file') as File;
      expect([sent.name, sent.size, sent.type]).toEqual(['eu.jpg', 3, 'image/jpeg']);
      request.flush(VERIFICATION);

      await expect(result).resolves.toEqual(VERIFICATION);
    });

    it('uses the code of each type in the route', async () => {
      const file = new File(['abc'], 'a.png', { type: 'image/png' });

      for (const type of ['id-front', 'id-back', 'selfie', 'proof-of-address'] as const) {
        const result = api.uploadDocument(type, file);
        http.expectOne(`${URL}/documents/${type}`).flush(VERIFICATION);
        await result;
      }
    });

    it('removes a photo with a DELETE to the route of its type, with no body', async () => {
      const result = api.removeDocument('id-back');

      const request = http.expectOne(`${URL}/documents/id-back`);
      expect(request.request.method).toBe('DELETE');
      request.flush(VERIFICATION);

      await expect(result).resolves.toEqual(VERIFICATION);
    });

    it('sends the documents to review with a POST to the verification route', async () => {
      const result = api.submitVerification();

      const request = http.expectOne(`${URL}/verification`);
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBeNull();
      request.flush({ status: 'in-review', note: '', documents: [] });

      await expect(result).resolves.toMatchObject({ status: 'in-review' });
    });

    it('passes the refusal on with its code, for the screen to read', async () => {
      const result = api.submitVerification();

      http
        .expectOne(`${URL}/verification`)
        .flush(
          { status: 409, code: 'marketplace.verification.documents_missing' },
          { status: 409, statusText: 'Conflict' },
        );

      await expect(result).rejects.toMatchObject({ status: 409 });
    });
  });
});
