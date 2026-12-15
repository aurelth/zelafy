import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import {
  apiFailure,
  ApiMock,
  createApiMock,
  deferred,
  LOGIN_KNOWN,
  LOGIN_NEW,
  networkFailure,
  PROFILE_COMPLETED,
  USER,
} from '../../../testing/auth-fakes';
import { SafeStorage } from '../storage/safe-storage';
import { AuthApi } from './auth.api';
import { AuthStore, SESSION_HINT_KEY } from './auth.store';

describe('AuthStore', () => {
  let api: ApiMock;
  let navigate: jest.SpiedFunction<Router['navigateByUrl']>;

  const create = async (options: { hint?: boolean } = {}) => {
    if (options.hint ?? false) {
      localStorage.setItem(SESSION_HINT_KEY, '1');
    }
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthApi, useValue: api }],
    });
    navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const store = TestBed.inject(AuthStore);
    await store.ready;
    return store;
  };

  beforeEach(() => {
    localStorage.clear();
    api = createApiMock();
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  describe('starting up', () => {
    it('is anonymous, without calling the API, when this browser never signed in', async () => {
      const store = await create();

      expect(store.status()).toBe('anonymous');
      expect(api.refresh).not.toHaveBeenCalled();
    });

    it('does not know who the person is until the first read ends', async () => {
      const pending = deferred<{ accessToken: string; accessTokenExpiresAt: string }>();
      api.refresh.mockReturnValue(pending.promise);
      localStorage.setItem(SESSION_HINT_KEY, '1');
      TestBed.configureTestingModule({
        providers: [provideRouter([]), { provide: AuthApi, useValue: api }],
      });

      const store = TestBed.inject(AuthStore);

      expect(store.status()).toBe('unknown');
      pending.resolve({ accessToken: 't', accessTokenExpiresAt: 'x' });
      api.me.mockResolvedValue(USER);
      await store.ready;
      expect(store.status()).toBe('authenticated');
    });

    it('restores the session silently: renews the token and reads the person', async () => {
      api.refresh.mockResolvedValue({ accessToken: 'novo', accessTokenExpiresAt: 'x' });
      api.me.mockResolvedValue(USER);

      const store = await create({ hint: true });

      expect(store.status()).toBe('authenticated');
      expect(store.accessToken()).toBe('novo');
      expect(store.user()).toEqual(USER);
      expect(store.profileComplete()).toBe(true);
    });

    it('is anonymous and forgets the reminder when the session is over (401)', async () => {
      api.refresh.mockRejectedValue(apiFailure(401, 'identity.session.invalid'));

      const store = await create({ hint: true });

      expect(store.status()).toBe('anonymous');
      expect(store.accessToken()).toBeNull();
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBeNull();
    });

    it('is anonymous but keeps the reminder when there is no network', async () => {
      api.refresh.mockRejectedValue(networkFailure());

      const store = await create({ hint: true });

      expect(store.status()).toBe('anonymous');
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBe('1');
    });

    it('does not take the person for signed in when it cannot read who they are', async () => {
      api.refresh.mockResolvedValue({ accessToken: 'novo', accessTokenExpiresAt: 'x' });
      api.me.mockRejectedValue(networkFailure());

      const store = await create({ hint: true });

      expect(store.status()).toBe('anonymous');
      expect(store.accessToken()).toBeNull();
      expect(store.profileComplete()).toBe(false);
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBe('1');
    });
  });

  describe('signing in', () => {
    it('opens the session in memory and leaves a reminder with no personal data', async () => {
      api.me.mockResolvedValue(USER);
      const store = await create();

      await store.signIn(LOGIN_KNOWN);

      expect(store.status()).toBe('authenticated');
      expect(store.accessToken()).toBe('access-1');
      expect(store.user()).toEqual(USER);
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBe('1');
      expect(localStorage.length).toBe(1);
    });

    it('never writes the token to storage', async () => {
      api.me.mockResolvedValue(USER);
      const store = await create();

      await store.signIn(LOGIN_KNOWN);

      expect(Object.values(localStorage).join('|')).not.toContain('access-1');
      expect(Object.values(sessionStorage).join('|')).not.toContain('access-1');
    });

    it('keeps what the login said about the profile when reading the person fails', async () => {
      api.me.mockRejectedValue(networkFailure());
      const store = await create();

      await store.signIn(LOGIN_NEW);

      expect(store.status()).toBe('authenticated');
      expect(store.profileComplete()).toBe(false);
      expect(store.user()).toBeNull();
    });

    it('takes the profile state from the person once it is read', async () => {
      api.me.mockResolvedValue({ ...USER, profileComplete: true });
      const store = await create();

      await store.signIn(LOGIN_NEW);

      expect(store.profileComplete()).toBe(true);
    });
  });

  describe('completing the profile', () => {
    it('swaps the token for the new one (which carries the role) and marks the profile complete', async () => {
      const store = await create();

      store.completeProfile(PROFILE_COMPLETED);

      expect(store.accessToken()).toBe('access-2');
      expect(store.user()).toEqual(USER);
      expect(store.profileComplete()).toBe(true);
      expect(store.status()).toBe('authenticated');
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBe('1');
    });
  });

  describe('setting the user', () => {
    it('keeps the person the API just returned, without touching the session', async () => {
      const store = await create();
      store.completeProfile(PROFILE_COMPLETED);

      store.setUser({ ...USER, name: 'Marina Lima' });

      expect(store.user()?.name).toBe('Marina Lima');
      expect(store.profileComplete()).toBe(true);
      expect(store.accessToken()).toBe('access-2');
      expect(store.status()).toBe('authenticated');
    });

    it('also follows what the API says about the profile being complete', async () => {
      api.me.mockRejectedValue(networkFailure());
      const store = await create();
      await store.signIn(LOGIN_NEW);
      expect(store.profileComplete()).toBe(false);

      store.setUser(USER);

      expect(store.profileComplete()).toBe(true);
    });
  });

  describe('renewing the session', () => {
    it('renews the token', async () => {
      api.refresh.mockResolvedValue({ accessToken: 'renovado', accessTokenExpiresAt: 'x' });
      const store = await create();

      await expect(store.renewSession()).resolves.toBe('renewed');

      expect(store.accessToken()).toBe('renovado');
    });

    it('uses one single request for calls made together: the refresh token works once', async () => {
      const pending = deferred<{ accessToken: string; accessTokenExpiresAt: string }>();
      api.refresh.mockReturnValue(pending.promise);
      const store = await create();

      const first = store.renewSession();
      const second = store.renewSession();
      pending.resolve({ accessToken: 'um-so', accessTokenExpiresAt: 'x' });

      await expect(Promise.all([first, second])).resolves.toEqual(['renewed', 'renewed']);
      expect(api.refresh).toHaveBeenCalledTimes(1);
    });

    it('asks again on a later call', async () => {
      api.refresh.mockResolvedValue({ accessToken: 'a', accessTokenExpiresAt: 'x' });
      const store = await create();

      await store.renewSession();
      await store.renewSession();

      expect(api.refresh).toHaveBeenCalledTimes(2);
    });

    it('says the session is invalid on a 401', async () => {
      api.refresh.mockRejectedValue(apiFailure(401, 'identity.session.invalid'));
      const store = await create();

      await expect(store.renewSession()).resolves.toBe('invalid');
    });

    it('says it could not know when the server or the network failed', async () => {
      const store = await create();

      api.refresh.mockRejectedValueOnce(networkFailure());
      await expect(store.renewSession()).resolves.toBe('unavailable');

      api.refresh.mockRejectedValueOnce(apiFailure(500, 'internal.error'));
      await expect(store.renewSession()).resolves.toBe('unavailable');
    });
  });

  describe('ending the session', () => {
    it('expiring clears everything and sends the person to the sign-in page', async () => {
      const store = await create();
      store.completeProfile(PROFILE_COMPLETED);

      await store.expireSession();

      expect(store.status()).toBe('anonymous');
      expect(store.accessToken()).toBeNull();
      expect(store.user()).toBeNull();
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBeNull();
      expect(navigate).toHaveBeenCalledWith('/entrar');
    });

    it('signing out tells the server, clears everything and goes to the home page', async () => {
      api.logout.mockResolvedValue(null);
      const store = await create();
      store.completeProfile(PROFILE_COMPLETED);

      await store.signOut();

      expect(api.logout).toHaveBeenCalledTimes(1);
      expect(store.status()).toBe('anonymous');
      expect(store.accessToken()).toBeNull();
      expect(localStorage.getItem(SESSION_HINT_KEY)).toBeNull();
      expect(navigate).toHaveBeenCalledWith('/');
    });

    it('signs out locally even when the server cannot be reached', async () => {
      api.logout.mockRejectedValue(networkFailure());
      const store = await create();
      store.completeProfile(PROFILE_COMPLETED);

      await store.signOut();

      expect(store.status()).toBe('anonymous');
      expect(store.accessToken()).toBeNull();
      expect(navigate).toHaveBeenCalledWith('/');
    });
  });

  it('stores the reminder through the safe storage (blocked storage does not break signing in)', async () => {
    api.me.mockResolvedValue(USER);
    const store = await create();
    const storage = TestBed.inject(SafeStorage);
    jest.spyOn(storage, 'set').mockImplementation(() => undefined);

    await store.signIn(LOGIN_KNOWN);

    expect(store.status()).toBe('authenticated');
  });
});
