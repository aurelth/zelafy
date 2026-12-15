import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, Routes, UrlTree, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ApiMock, createApiMock, deferred, USER } from '../../../testing/auth-fakes';
import { AuthApi } from './auth.api';
import { guestOnly, homeAccess, memberOnly, signupOnly } from './auth.guards';
import { SESSION_HINT_KEY } from './auth.store';

@Component({ template: 'página' })
class Page {}

const routes: Routes = [
  { path: '', canActivate: [homeAccess], component: Page },
  { path: 'entrar', canActivate: [guestOnly], component: Page },
  { path: 'cadastro', canActivate: [signupOnly], component: Page },
  { path: 'perfil', canActivate: [memberOnly], component: Page },
];

type Who = 'anonymous' | 'complete' | 'incomplete';

describe('route guards', () => {
  let api: ApiMock;

  const open = async (who: Who, url: string): Promise<string> => {
    localStorage.clear();
    api = createApiMock();
    if (who !== 'anonymous') {
      localStorage.setItem(SESSION_HINT_KEY, '1');
      api.refresh.mockResolvedValue({ accessToken: 't', accessTokenExpiresAt: 'x' });
      api.me.mockResolvedValue({ ...USER, profileComplete: who === 'complete' });
    }
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), { provide: AuthApi, useValue: api }],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    return TestBed.inject(Router).url;
  };

  describe('the sign-in page (guestOnly)', () => {
    it('is open to someone who has not signed in', async () => {
      await expect(open('anonymous', '/entrar')).resolves.toBe('/entrar');
    });

    it('sends someone who is signed in to the home page', async () => {
      await expect(open('complete', '/entrar')).resolves.toBe('/');
    });

    it('sends someone who still has to complete the profile to the signup page', async () => {
      await expect(open('incomplete', '/entrar')).resolves.toBe('/cadastro');
    });
  });

  describe('the signup page (signupOnly)', () => {
    it('sends someone who has not signed in to the sign-in page', async () => {
      await expect(open('anonymous', '/cadastro')).resolves.toBe('/entrar');
    });

    it('is open to someone who still has to complete the profile', async () => {
      await expect(open('incomplete', '/cadastro')).resolves.toBe('/cadastro');
    });

    it('sends someone who already completed the profile to the home page', async () => {
      await expect(open('complete', '/cadastro')).resolves.toBe('/');
    });
  });

  describe('the home page (homeAccess)', () => {
    it('is open to everyone who has nothing left to do', async () => {
      await expect(open('anonymous', '/')).resolves.toBe('/');
      TestBed.resetTestingModule();
      await expect(open('complete', '/')).resolves.toBe('/');
    });

    it('sends someone who still has to complete the profile to the signup page', async () => {
      await expect(open('incomplete', '/')).resolves.toBe('/cadastro');
    });
  });

  describe('the pages of members (memberOnly)', () => {
    /** O que a guarda decide sozinha, sem a segunda guarda da rota para onde ela manda. */
    const decide = async (who: Who): Promise<string> => {
      await open(who, '/entrar');
      const state = TestBed.inject(Router).routerState.snapshot;
      const result = await TestBed.runInInjectionContext(() => memberOnly(state.root, state));
      return result === true ? 'open' : TestBed.inject(Router).serializeUrl(result as UrlTree);
    };

    it('decides by itself: the sign-in page, the signup page, or open', async () => {
      await expect(decide('anonymous')).resolves.toBe('/entrar');
      TestBed.resetTestingModule();
      await expect(decide('incomplete')).resolves.toBe('/cadastro');
      TestBed.resetTestingModule();
      await expect(decide('complete')).resolves.toBe('open');
    });

    it('sends someone who has not signed in to the sign-in page', async () => {
      await expect(open('anonymous', '/perfil')).resolves.toBe('/entrar');
    });

    it('sends someone who still has to complete the profile to the signup page', async () => {
      await expect(open('incomplete', '/perfil')).resolves.toBe('/cadastro');
    });

    it('is open to someone who signed in and has a complete profile', async () => {
      await expect(open('complete', '/perfil')).resolves.toBe('/perfil');
    });
  });

  it('waits for the first read of the session before deciding', async () => {
    localStorage.clear();
    localStorage.setItem(SESSION_HINT_KEY, '1');
    api = createApiMock();
    const pending = deferred<{ accessToken: string; accessTokenExpiresAt: string }>();
    api.refresh.mockReturnValue(pending.promise);
    api.me.mockResolvedValue({ ...USER, profileComplete: true });
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), { provide: AuthApi, useValue: api }],
    });
    const harness = await RouterTestingHarness.create();

    const navigation = harness.navigateByUrl('/entrar');
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(TestBed.inject(Router).url).not.toBe('/entrar');

    pending.resolve({ accessToken: 't', accessTokenExpiresAt: 'x' });
    await navigation;

    // A sessão voltou: quem entrou não vê a tela de entrar.
    expect(TestBed.inject(Router).url).toBe('/');
  });
});
