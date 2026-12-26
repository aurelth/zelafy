import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthApi } from './auth.api';

describe('AuthApi', () => {
  let api: AuthApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(AuthApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('asks how people sign in here', async () => {
    const mode = api.loginMode();

    const request = http.expectOne('/api/auth/mode');
    expect(request.request.method).toBe('GET');
    request.flush({ codeRequired: false });

    await expect(mode).resolves.toEqual({ codeRequired: false });
  });

  it('enters with only the phone in the body', async () => {
    const result = api.enterDirectly('47988887766');

    const request = http.expectOne('/api/auth/direct');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ phone: '47988887766' });
    request.flush({ userId: 'u1', accessToken: 't' });

    await expect(result).resolves.toMatchObject({ userId: 'u1', accessToken: 't' });
  });

  it('asks for a code with the phone in the body', async () => {
    const sent = api.requestCode('47988887766');

    const request = http.expectOne('/api/auth/code');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ phone: '47988887766' });
    request.flush({ maskedPhone: '(47) 9****-7766', resendAfterSeconds: 60, requestsLeft: 2 });

    await expect(sent).resolves.toEqual({
      maskedPhone: '(47) 9****-7766',
      resendAfterSeconds: 60,
      requestsLeft: 2,
    });
  });

  it('confirms the code with the phone and the code in the body', async () => {
    const result = api.verifyCode('47988887766', '123456');

    const request = http.expectOne('/api/auth/code/verify');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ phone: '47988887766', code: '123456' });
    request.flush({ userId: 'u1', isNewUser: true, profileComplete: false, accessToken: 't' });

    await expect(result).resolves.toMatchObject({ userId: 'u1', accessToken: 't' });
  });

  it('refreshes with no body: the cookie carries the token', async () => {
    const renewed = api.refresh();

    const request = http.expectOne('/api/auth/refresh');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush({ accessToken: 'novo', accessTokenExpiresAt: '2026-12-14T00:00:00Z' });

    await expect(renewed).resolves.toMatchObject({ accessToken: 'novo' });
  });

  it('changes the name with a PATCH on the person, and returns the person as the API shows them', async () => {
    const changed = api.updateProfile({ name: 'Marina Lima' });

    const request = http.expectOne('/api/auth/me');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ name: 'Marina Lima' });
    request.flush({ id: 'u1', name: 'Marina Lima', roles: ['client'], profileComplete: true });

    await expect(changed).resolves.toMatchObject({ id: 'u1', name: 'Marina Lima' });
  });

  it('logs out with an empty request', async () => {
    const done = api.logout();

    const request = http.expectOne('/api/auth/logout');
    expect(request.request.method).toBe('POST');
    request.flush(null, { status: 204, statusText: 'No Content' });

    await expect(done).resolves.toBeNull();
  });

  it('reads the current user', async () => {
    const user = api.me();

    const request = http.expectOne('/api/auth/me');
    expect(request.request.method).toBe('GET');
    request.flush({ id: 'u1', name: 'Marina Souza', roles: ['client'], profileComplete: true });

    await expect(user).resolves.toMatchObject({ name: 'Marina Souza' });
  });

  it('sends the name, the role and the acceptance of the terms to complete the profile', async () => {
    const done = api.completeProfile({
      name: 'Marina Souza',
      role: 'professional',
      acceptedTerms: true,
    });

    const request = http.expectOne('/api/auth/profile');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      name: 'Marina Souza',
      role: 'professional',
      acceptedTerms: true,
    });
    request.flush({ user: { id: 'u1' }, accessToken: 't2', accessTokenExpiresAt: 'x' });

    await expect(done).resolves.toMatchObject({ accessToken: 't2' });
  });

  it('rejects with the HTTP error so the caller can read the problem', async () => {
    const sent = api.requestCode('1');

    http
      .expectOne('/api/auth/code')
      .flush({ code: 'validation.failed' }, { status: 400, statusText: 'Bad Request' });

    await expect(sent).rejects.toMatchObject({ status: 400 });
  });
});
