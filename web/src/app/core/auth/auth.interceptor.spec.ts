import { jest } from '@jest/globals';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import {
  apiFailure,
  ApiMock,
  createApiMock,
  networkFailure,
  PROFILE_COMPLETED,
} from '../../../testing/auth-fakes';
import { AuthApi } from './auth.api';
import { authInterceptor } from './auth.interceptor';
import { AuthStore } from './auth.store';

describe('authInterceptor', () => {
  let api: ApiMock;
  let http: HttpClient;
  let backend: HttpTestingController;
  let auth: InstanceType<typeof AuthStore>;
  let navigate: jest.SpiedFunction<Router['navigateByUrl']>;

  const signedIn = async (): Promise<void> => {
    await auth.ready;
    auth.completeProfile(PROFILE_COMPLETED);
  };

  beforeEach(() => {
    localStorage.clear();
    api = createApiMock();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthApi, useValue: api },
      ],
    });
    navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthStore);
  });

  afterEach(() => {
    backend.verify();
    jest.restoreAllMocks();
  });

  it('sends no Authorization header while nobody is signed in', async () => {
    await auth.ready;

    http.get('/api/auth/me').subscribe();

    expect(backend.expectOne('/api/auth/me').request.headers.has('Authorization')).toBe(false);
  });

  it('adds the access token to calls to the API', async () => {
    await signedIn();

    http.get('/api/auth/me').subscribe();

    expect(backend.expectOne('/api/auth/me').request.headers.get('Authorization')).toBe(
      'Bearer access-2',
    );
  });

  it.each([
    '/api/auth/mode',
    '/api/auth/direct',
    '/api/auth/code',
    '/api/auth/code/verify',
    '/api/auth/refresh',
    '/api/auth/logout',
  ])('does not send the token to %s (it opens or ends the session)', async (url) => {
    await signedIn();

    http.post(url, null).subscribe();

    expect(backend.expectOne(url).request.headers.has('Authorization')).toBe(false);
  });

  it('ignores the query string when deciding that a route is an open one', async () => {
    await signedIn();

    http.post('/api/auth/refresh?x=1', null).subscribe();

    expect(backend.expectOne('/api/auth/refresh?x=1').request.headers.has('Authorization')).toBe(
      false,
    );
  });

  it('never sends the token to an address that is not the own API', async () => {
    await signedIn();

    http.get('https://example.com/api/x').subscribe();
    http.get('/assets/logo.svg').subscribe();

    expect(
      backend.expectOne('https://example.com/api/x').request.headers.has('Authorization'),
    ).toBe(false);
    expect(backend.expectOne('/assets/logo.svg').request.headers.has('Authorization')).toBe(false);
  });

  it('renews the session on a 401 and repeats the call with the new token', async () => {
    await signedIn();
    api.refresh.mockResolvedValue({ accessToken: 'novo', accessTokenExpiresAt: 'x' });
    const result = jest.fn();

    http.get('/api/auth/me').subscribe(result);
    backend.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });
    await Promise.resolve();
    await new Promise((resolve) => setTimeout(resolve));

    const retry = backend.expectOne('/api/auth/me');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer novo');
    retry.flush({ ok: true });
    expect(result).toHaveBeenCalledWith({ ok: true });
    expect(api.refresh).toHaveBeenCalledTimes(1);
  });

  it('tries only once: a second 401 goes to whoever made the call', async () => {
    await signedIn();
    api.refresh.mockResolvedValue({ accessToken: 'novo', accessTokenExpiresAt: 'x' });
    const failed = jest.fn();

    http.get('/api/auth/me').subscribe({ error: failed });
    backend.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });
    await new Promise((resolve) => setTimeout(resolve));
    backend.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toHaveBeenCalledTimes(1);
    expect(api.refresh).toHaveBeenCalledTimes(1);
  });

  it('ends the session and sends the person to sign in when the renewal says it is over', async () => {
    await signedIn();
    api.refresh.mockRejectedValue(apiFailure(401, 'identity.session.invalid'));
    const failed = jest.fn();

    http.get('/api/auth/me').subscribe({ error: failed });
    backend.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });
    await new Promise((resolve) => setTimeout(resolve));

    expect(failed).toHaveBeenCalledTimes(1);
    expect(auth.status()).toBe('anonymous');
    expect(navigate).toHaveBeenCalledWith('/entrar');
  });

  it('keeps the session and the original error when the renewal could not be asked (no network)', async () => {
    await signedIn();
    api.refresh.mockRejectedValue(networkFailure());
    const failed = jest.fn();

    http.get('/api/auth/me').subscribe({ error: failed });
    backend.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });
    await new Promise((resolve) => setTimeout(resolve));

    expect(failed).toHaveBeenCalledTimes(1);
    expect(auth.status()).toBe('authenticated');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('does not touch errors that are not 401', async () => {
    await signedIn();
    const failed = jest.fn();

    http.get('/api/auth/me').subscribe({ error: failed });
    backend.expectOne('/api/auth/me').flush({}, { status: 500, statusText: 'Server Error' });

    expect(failed).toHaveBeenCalledTimes(1);
    expect(api.refresh).not.toHaveBeenCalled();
  });

  it('does not try to renew when the call carried no token (nobody was signed in)', async () => {
    await auth.ready;
    const failed = jest.fn();

    http.get('/api/auth/me').subscribe({ error: failed });
    backend.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toHaveBeenCalledTimes(1);
    expect(api.refresh).not.toHaveBeenCalled();
  });

  it('shares one renewal between calls that fail together', async () => {
    await signedIn();
    api.refresh.mockResolvedValue({ accessToken: 'novo', accessTokenExpiresAt: 'x' });

    http.get('/api/a').subscribe();
    http.get('/api/b').subscribe();
    backend.expectOne('/api/a').flush({}, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/b').flush({}, { status: 401, statusText: 'Unauthorized' });
    await new Promise((resolve) => setTimeout(resolve));

    expect(api.refresh).toHaveBeenCalledTimes(1);
    backend.expectOne('/api/a').flush({});
    backend.expectOne('/api/b').flush({});
  });
});
