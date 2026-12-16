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
    request.flush({ ...input, updatedAt: '2026-12-15T12:00:00Z' });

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
});
