import { jest } from '@jest/globals';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Title } from '@angular/platform-browser';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ApiMock, apiFailure, createApiMock, USER } from '../testing/auth-fakes';
import { CurrentUser } from './core/auth/auth.models';
import { routes } from './app.routes';
import { AdminAccessApi } from './core/auth/admin-access.api';
import { AuthApi } from './core/auth/auth.api';
import { AdminCatalogApi } from './features/admin/catalog/admin-catalog.api';
import { SESSION_HINT_KEY } from './core/auth/auth.store';
import { fakeAddressApi } from '../testing/address-fakes';
import { ADMIN_CATALOG, fakeCatalog } from '../testing/catalog-fakes';
import { installMatchMedia } from '../testing/match-media';
import { fakeObjectUrls } from '../testing/object-urls';
import { fakeOrdersApi } from '../testing/order-fakes';

describe('routes', () => {
  let api: ApiMock;

  const open = async (
    url: string,
    who: 'anonymous' | 'complete' | 'incomplete' = 'anonymous',
    roles: CurrentUser['roles'] = USER.roles,
    adminAccess: () => Promise<unknown> = () => Promise.resolve(),
    codeRequired = true,
  ) => {
    localStorage.clear();
    installMatchMedia(false);
    api = createApiMock();
    api.loginMode.mockResolvedValue({ codeRequired });
    if (who !== 'anonymous') {
      localStorage.setItem(SESSION_HINT_KEY, '1');
      api.refresh.mockResolvedValue({ accessToken: 't', accessTokenExpiresAt: 'x' });
      api.me.mockResolvedValue({ ...USER, roles, profileComplete: who === 'complete' });
    }
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        fakeCatalog().provider,
        fakeAddressApi().provider,
        fakeOrdersApi().provider,
        { provide: AuthApi, useValue: api },
        { provide: AdminAccessApi, useValue: { check: adminAccess } },
        { provide: AdminCatalogApi, useValue: { get: () => Promise.resolve(ADMIN_CATALOG) } },
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();
    return {
      url: TestBed.inject(Router).url,
      page: harness.routeNativeElement!,
      title: TestBed.inject(Title).getTitle(),
    };
  };

  it('opens the sign-in page for someone who has not signed in', async () => {
    const { url, page, title } = await open('/entrar');

    expect(url).toBe('/entrar');
    expect(page.querySelector('h1')?.textContent).toBe('Entre ou crie sua conta');
    expect(title).toBe('Entrar no Zelafy');
  });

  it('already knows how people sign in here when the sign-in page appears', async () => {
    const button = (page: HTMLElement) => page.querySelector('button[type="submit"]')?.textContent;

    expect(button((await open('/entrar')).page)?.trim()).toBe('Receber código');
    TestBed.resetTestingModule();
    const direct = await open('/entrar', 'anonymous', USER.roles, undefined, false);

    expect(button(direct.page)?.trim()).toBe('Entrar');
  });

  it('does not ask how people sign in on the other pages', async () => {
    await open('/');

    expect(api.loginMode).not.toHaveBeenCalled();
  });

  it('sends someone who has not signed in from the signup page to the sign-in page', async () => {
    const { url, page } = await open('/cadastro');

    expect(url).toBe('/entrar');
    expect(page.querySelector('h1')?.textContent).toBe('Entre ou crie sua conta');
  });

  it('opens the signup page for someone who still has to complete the profile', async () => {
    const { url, page, title } = await open('/cadastro', 'incomplete');

    expect(url).toBe('/cadastro');
    expect(page.querySelector('h1')?.textContent).toBe('Complete seu cadastro');
    expect(title).toBe('Complete seu cadastro | Zelafy');
  });

  it('keeps someone with an incomplete profile on the signup page, wherever they go', async () => {
    expect((await open('/', 'incomplete')).url).toBe('/cadastro');
    TestBed.resetTestingModule();
    expect((await open('/entrar', 'incomplete')).url).toBe('/cadastro');
  });

  it('shows the home page to someone who has not signed in, with "Entrar" and "Criar conta"', async () => {
    const { url, page } = await open('/');

    expect(url).toBe('/');
    expect(page.querySelector('zf-home-web h1')?.textContent).toContain(
      'O serviço que você precisa',
    );
    expect(page.querySelector('zf-site-header a[zfButton="compact"]')?.textContent).toBe(
      'Criar conta',
    );
    expect(page.querySelector('zf-tab-bar')).toBeNull();
  });

  it('shows the home page to someone who signed in, with the account menu and the tab bar', async () => {
    const { url, page } = await open('/', 'complete');

    expect(url).toBe('/');
    expect(page.querySelector('zf-site-header zf-user-menu')?.textContent).toContain('Marina');
    expect(page.querySelector('zf-tab-bar')).not.toBeNull();
  });

  it('opens the profile of someone who signed in, with its own title', async () => {
    const { url, page, title } = await open('/perfil', 'complete');

    expect(url).toBe('/perfil');
    expect(page.querySelector('h1')?.textContent).toBe('Perfil');
    expect(page.textContent).toContain('Marina Souza');
    expect(title).toBe('Perfil | Zelafy');
  });

  it('sends someone who has not signed in from the profile to the sign-in page', async () => {
    const { url, page } = await open('/perfil');

    expect(url).toBe('/entrar?voltar=%2Fperfil');
    expect(page.querySelector('h1')?.textContent).toBe('Entre ou crie sua conta');
  });

  it('sends someone with an incomplete profile from the profile to the signup page', async () => {
    expect((await open('/perfil', 'incomplete')).url).toBe('/cadastro');
  });

  it('opens the edit page of someone who signed in, with its own title', async () => {
    const { url, page, title } = await open('/perfil/editar', 'complete');

    expect(url).toBe('/perfil/editar');
    expect(page.querySelector('h1')?.textContent).toBe('Editar perfil');
    expect(title).toBe('Editar perfil | Zelafy');
  });

  it('sends someone who has not signed in from the edit page to the sign-in page', async () => {
    expect((await open('/perfil/editar')).url).toBe('/entrar?voltar=%2Fperfil%2Feditar');
  });

  it('sends someone with an incomplete profile from the edit page to the signup page', async () => {
    expect((await open('/perfil/editar', 'incomplete')).url).toBe('/cadastro');
  });

  it('opens the first step of "Atender pelo Zelafy" for someone who signed in, with its own title', async () => {
    const { url, page, title } = await open('/atender', 'complete');

    expect(url).toBe('/atender');
    expect(page.querySelector('h1')?.textContent.trim()).toBe('Atender pelo Zelafy');
    expect(page.querySelector('zf-option-cards')).not.toBeNull();
    expect(title).toBe('Atender pelo Zelafy | Zelafy');
  });

  it('sends someone who has not signed in from "Atender" to the sign-in page', async () => {
    expect((await open('/atender')).url).toBe('/entrar?voltar=%2Fatender');
  });

  it('sends someone with an incomplete profile from "Atender" to the signup page', async () => {
    expect((await open('/atender', 'incomplete')).url).toBe('/cadastro');
  });

  it('opens the documents step of "Atender" for someone who signed in, with its own title', async () => {
    const { url, page, title } = await open('/atender/documentos', 'complete');

    expect(url).toBe('/atender/documentos');
    expect(page.querySelector('h1')?.textContent.trim()).toBe('Envie seus documentos');
    expect(title).toBe('Documentos | Zelafy');
  });

  it('sends someone who has not signed in from the documents step to the sign-in page', async () => {
    expect((await open('/atender/documentos')).url).toBe('/entrar?voltar=%2Fatender%2Fdocumentos');
  });

  it('sends someone with an incomplete profile from the documents step to the signup page', async () => {
    expect((await open('/atender/documentos', 'incomplete')).url).toBe('/cadastro');
  });

  it.each(['/painel', '/painel/pedidos/o-1', '/meus-pedidos/o-1/propostas/p-1'])(
    'sends someone who has not signed in from %s to the sign-in page',
    async (path) => {
      expect((await open(path)).url).toBe(`/entrar?voltar=${encodeURIComponent(path)}`);
    },
  );

  describe('the admin panel', () => {
    it('sends someone who has not signed in to the sign-in page, remembering where to return', async () => {
      const { url, page } = await open('/admin');

      expect(url).toBe('/entrar?voltar=%2Fadmin');
      expect(page.querySelector('h1')?.textContent).toBe('Entre ou crie sua conta');
    });

    it('sends someone with an incomplete profile to the signup page', async () => {
      expect((await open('/admin', 'incomplete')).url).toBe('/cadastro');
    });

    it('opens "Serviços e cidades" for an admin, with its own title', async () => {
      const { url, page, title } = await open('/admin/servicos', 'complete', ['client', 'admin']);

      expect(url).toBe('/admin/servicos');
      expect(page.querySelector('h1')?.textContent.trim()).toBe('Serviços e cidades');
      expect(title).toBe('Serviços e cidades | Zelafy');
    });

    it('does not open "Serviços e cidades" for someone the server does not let in', async () => {
      const refused = jest.fn<() => Promise<void>>().mockRejectedValue(apiFailure(403, 'x'));

      const { url } = await open('/admin/servicos', 'complete', ['client'], refused);
      expect(url).toBe('/admin/sem-acesso');
    });

    it('opens the panel on the Verification screen for an admin the server lets in, with its own title', async () => {
      const { url, page, title } = await open('/admin', 'complete', ['client', 'admin']);

      expect(url).toBe('/admin');
      expect(page.querySelector('h1')?.textContent).toBe('Verificação');
      expect(
        page.querySelector('aside[aria-label="Menu do painel administrativo"]'),
      ).not.toBeNull();
      expect(title).toBe('Painel administrativo | Zelafy');
    });

    it('shows "Sem acesso" to someone the server refuses, with its own title', async () => {
      const refused = jest
        .fn<AdminAccessApi['check']>()
        .mockRejectedValue(apiFailure(403, 'forbidden'));
      const { url, page, title } = await open('/admin', 'complete', ['client'], refused);

      expect(url).toBe('/admin/sem-acesso');
      expect(page.querySelector('h1')?.textContent.trim()).toBe(
        'Esta área é só para a equipe do Zelafy',
      );
      expect(title).toBe('Sem acesso | Zelafy');
    });

    it('does not show "Sem acesso" to someone who has not signed in', async () => {
      expect((await open('/admin/sem-acesso')).url).toBe('/entrar?voltar=%2Fadmin%2Fsem-acesso');
    });
  });

  it('opens "Como funciona" for anyone, signed in or not, with its own title', async () => {
    const { url, page, title } = await open('/como-funciona');

    expect(url).toBe('/como-funciona');
    expect(page.querySelector('h1')?.textContent).toContain('Serviço combinado.');
    expect(title).toBe('Como funciona | Zelafy');
  });

  it('keeps "Como funciona" open for someone who is already signed in', async () => {
    expect((await open('/como-funciona', 'complete')).url).toBe('/como-funciona');
  });

  it('opens "Para profissionais" for anyone, signed in or not, with its own title', async () => {
    const { url, page, title } = await open('/para-profissionais');

    expect(url).toBe('/para-profissionais');
    expect(page.querySelector('h1')?.textContent).toContain('Mais clientes de verdade.');
    expect(title).toBe('Para profissionais | Zelafy');
  });

  it('keeps "Para profissionais" open for someone who is already signed in', async () => {
    expect((await open('/para-profissionais', 'complete')).url).toBe('/para-profissionais');
  });

  it('opens the waiting list of a city for someone who signed in, with its own title', async () => {
    const { url, page, title } = await open('/lista-de-espera/4204202', 'complete');

    expect(url).toBe('/lista-de-espera/4204202');
    expect(page.querySelector('main h2')?.textContent).toContain('Ainda não atendemos Chapecó');
    expect(title).toBe('Lista de espera | Zelafy');
  });

  it('sends someone who has not signed in from the waiting list to the sign-in page, remembering where to return', async () => {
    const { url } = await open('/lista-de-espera/4204202');

    expect(url).toBe('/entrar?voltar=%2Flista-de-espera%2F4204202');
  });

  it('opens "Em breve" for anyone, with its own title', async () => {
    const { url, page, title } = await open('/em-breve');

    expect(url).toBe('/em-breve');
    expect(page.querySelector('h1')?.textContent).toContain('Estamos preparando esta parte');
    expect(title).toBe('Em breve | Zelafy');
  });

  it.each([
    ['/termos-de-uso', 'Termos de Uso', 'Termos de Uso | Zelafy'],
    ['/politica-de-privacidade', 'Política de Privacidade', 'Política de Privacidade | Zelafy'],
  ])('opens %s, for anyone, with its own title', async (path, heading, windowTitle) => {
    const { url, page, title } = await open(path);

    expect(url).toBe(path);
    expect(page.querySelector('h1')?.textContent).toBe(heading);
    expect(title).toBe(windowTitle);
  });

  it('sends an unknown address back to the home page', async () => {
    const { url, page } = await open('/nao-existe');

    expect(url).toBe('/');
    expect(page.querySelector('zf-home-web h1')?.textContent).toContain(
      'O serviço que você precisa',
    );
  });

  it('opens the order to anyone, but sends someone who did not finish the sign-up to finish it', async () => {
    const { url, page, title } = await open('/pedir');
    expect(url).toBe('/pedir');
    expect(page.querySelector('h1')?.textContent.trim()).toBe('Descreva o que você precisa');
    expect(title).toBe('Pedir orçamentos | Zelafy');

    TestBed.resetTestingModule();
    expect((await open('/pedir', 'incomplete')).url).toBe('/cadastro');
  });

  it.each(['/meus-pedidos', '/meus-pedidos/o-1'])(
    'asks for the account before %s, and opens it for someone who signed in',
    async (path) => {
      fakeObjectUrls();
      expect((await open(path)).url).toBe(`/entrar?voltar=${encodeURIComponent(path)}`);

      TestBed.resetTestingModule();
      expect((await open(path, 'complete')).url).toBe(path);
    },
  );
});
