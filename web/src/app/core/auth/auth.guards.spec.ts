import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, Routes, UrlTree, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { jest } from '@jest/globals';
import {
  ApiMock,
  apiFailure,
  createApiMock,
  deferred,
  networkFailure,
  USER,
} from '../../../testing/auth-fakes';
import { AdminAccessApi } from './admin-access.api';
import { AuthApi } from './auth.api';
import { adminOnly, guestOnly, homeAccess, memberOnly, signupOnly } from './auth.guards';
import { CurrentUser } from './auth.models';
import { SESSION_HINT_KEY } from './auth.store';

@Component({ template: 'página' })
class Page {}

const routes: Routes = [
  { path: '', canActivate: [homeAccess], component: Page },
  { path: 'entrar', canActivate: [guestOnly], component: Page },
  { path: 'cadastro', canActivate: [signupOnly], component: Page },
  { path: 'perfil', canActivate: [memberOnly], component: Page },
  { path: 'admin', canActivate: [adminOnly], component: Page },
  { path: 'admin/sem-acesso', canActivate: [memberOnly], component: Page },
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
    /** O que a guarda decide sozinha, sem a segunda guarda da rota para onde ela manda, para quem pede `/perfil`. */
    const decide = async (who: Who): Promise<string> => {
      await open(who, '/entrar');
      const state = TestBed.inject(Router).routerState.snapshot;
      Object.defineProperty(state, 'url', { value: '/perfil' });
      const result = await TestBed.runInInjectionContext(() => memberOnly(state.root, state));
      return result === true ? 'open' : TestBed.inject(Router).serializeUrl(result as UrlTree);
    };

    it('decides by itself: the sign-in page, the signup page, or open', async () => {
      await expect(decide('anonymous')).resolves.toBe('/entrar?voltar=%2Fperfil');
      TestBed.resetTestingModule();
      await expect(decide('incomplete')).resolves.toBe('/cadastro');
      TestBed.resetTestingModule();
      await expect(decide('complete')).resolves.toBe('open');
    });

    it('sends someone who has not signed in to the sign-in page, and back to the page asked for after the code', async () => {
      await expect(open('anonymous', '/perfil')).resolves.toBe('/entrar?voltar=%2Fperfil');
    });

    it('keeps the hyphens and bars of the page asked for', async () => {
      await expect(open('anonymous', '/admin/sem-acesso')).resolves.toBe(
        '/entrar?voltar=%2Fadmin%2Fsem-acesso',
      );
    });

    it('does not carry a page that has a query string or an anchor: the person signs in and goes to the home page', async () => {
      await expect(open('anonymous', '/perfil?aba=1')).resolves.toBe('/entrar');
      TestBed.resetTestingModule();
      await expect(open('anonymous', '/perfil#topo')).resolves.toBe('/entrar');
    });

    it('sends someone who still has to complete the profile to the signup page', async () => {
      await expect(open('incomplete', '/perfil')).resolves.toBe('/cadastro');
    });

    it('is open to someone who signed in and has a complete profile', async () => {
      await expect(open('complete', '/perfil')).resolves.toBe('/perfil');
    });
  });

  describe('the admin panel (adminOnly)', () => {
    let check: jest.Mock<AdminAccessApi['check']>;

    /** `roles` é o que a leitura de quem é (do banco) diz; `check` é o que o servidor responde à pergunta. */
    const openAdmin = async (
      who: Who,
      answers: unknown[] = [undefined],
      roles: CurrentUser['roles'] = ['client'],
    ): Promise<string> => {
      localStorage.clear();
      api = createApiMock();
      if (who !== 'anonymous') {
        localStorage.setItem(SESSION_HINT_KEY, '1');
        api.refresh.mockResolvedValue({ accessToken: 't2', accessTokenExpiresAt: 'x' });
        api.me.mockResolvedValue({ ...USER, roles, profileComplete: who === 'complete' });
      }
      check = jest.fn<AdminAccessApi['check']>();
      for (const answer of answers) {
        if (answer === undefined) {
          check.mockResolvedValueOnce(undefined);
        } else {
          check.mockRejectedValueOnce(answer);
        }
      }
      TestBed.configureTestingModule({
        providers: [
          provideRouter(routes),
          { provide: AuthApi, useValue: api },
          { provide: AdminAccessApi, useValue: { check } },
        ],
      });
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/admin');
      return TestBed.inject(Router).url;
    };

    const forbidden = (): unknown => apiFailure(403, 'forbidden');

    it('sends someone who has not signed in to the sign-in page, which brings them back to the panel', async () => {
      await expect(openAdmin('anonymous')).resolves.toBe('/entrar?voltar=%2Fadmin');
      expect(check).not.toHaveBeenCalled();
    });

    it('sends someone who still has to complete the profile to the signup page, without asking the server', async () => {
      await expect(openAdmin('incomplete')).resolves.toBe('/cadastro');
      expect(check).not.toHaveBeenCalled();
    });

    it('opens the panel when the server says the person may enter', async () => {
      await expect(openAdmin('complete', [undefined], ['client', 'admin'])).resolves.toBe('/admin');
      expect(check).toHaveBeenCalledTimes(1);
    });

    it('shows "Sem acesso" when the server says no, and never renews the session of someone who is not an admin', async () => {
      await expect(openAdmin('complete', [forbidden()], ['client'])).resolves.toBe(
        '/admin/sem-acesso',
      );
      expect(check).toHaveBeenCalledTimes(1);
      expect(api.refresh).toHaveBeenCalledTimes(1); // só a leitura da sessão ao abrir a página
    });

    it('renews the session once and asks again when the screen knows the person is an admin but the old token does not carry the role yet', async () => {
      await expect(
        openAdmin('complete', [forbidden(), undefined], ['client', 'admin']),
      ).resolves.toBe('/admin');
      expect(check).toHaveBeenCalledTimes(2);
      expect(api.refresh).toHaveBeenCalledTimes(2); // a leitura da sessão e a renovação da guarda
    });

    it('shows "Sem acesso" when even the new token is refused, and asks only twice', async () => {
      await expect(
        openAdmin('complete', [forbidden(), forbidden()], ['client', 'admin']),
      ).resolves.toBe('/admin/sem-acesso');
      expect(check).toHaveBeenCalledTimes(2);
    });

    it('does not ask again when the renewal did not work', async () => {
      localStorage.clear();
      api = createApiMock();
      localStorage.setItem(SESSION_HINT_KEY, '1');
      api.refresh
        .mockResolvedValueOnce({ accessToken: 't', accessTokenExpiresAt: 'x' })
        .mockRejectedValueOnce(networkFailure());
      api.me.mockResolvedValue({ ...USER, roles: ['client', 'admin'], profileComplete: true });
      check = jest.fn<AdminAccessApi['check']>().mockRejectedValue(forbidden());
      TestBed.configureTestingModule({
        providers: [
          provideRouter(routes),
          { provide: AuthApi, useValue: api },
          { provide: AdminAccessApi, useValue: { check } },
        ],
      });
      const harness = await RouterTestingHarness.create();

      await harness.navigateByUrl('/admin');

      expect(TestBed.inject(Router).url).toBe('/admin/sem-acesso');
      expect(check).toHaveBeenCalledTimes(1);
    });

    it('decides, when the server says the session is not valid, for the sign-in page with the way back', async () => {
      // A primeira resposta cai na guarda da tela de entrar (a sessão ainda vale para a loja); a segunda é a da guarda.
      await openAdmin('complete', [
        apiFailure(401, 'unauthorized'),
        apiFailure(401, 'unauthorized'),
      ]);
      const state = TestBed.inject(Router).routerState.snapshot;

      const result = await TestBed.runInInjectionContext(() => adminOnly(state.root, state));

      expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe(
        '/entrar?voltar=%2Fadmin',
      );
    });

    it.each([
      ['no network', networkFailure()],
      ['a server error', apiFailure(500, 'internal')],
      ['a gateway error', apiFailure(502, 'bad-gateway')],
    ])('stays closed on %s: "Sem acesso"', async (_name, failure) => {
      await expect(openAdmin('complete', [failure], ['client', 'admin'])).resolves.toBe(
        '/admin/sem-acesso',
      );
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
