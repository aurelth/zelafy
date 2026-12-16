import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Title } from '@angular/platform-browser';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { ApiMock, createApiMock, USER } from '../testing/auth-fakes';
import { routes } from './app.routes';
import { AuthApi } from './core/auth/auth.api';
import { SESSION_HINT_KEY } from './core/auth/auth.store';
import { installMatchMedia } from '../testing/match-media';

describe('routes', () => {
  let api: ApiMock;

  const open = async (url: string, who: 'anonymous' | 'complete' | 'incomplete' = 'anonymous') => {
    localStorage.clear();
    installMatchMedia(false);
    api = createApiMock();
    if (who !== 'anonymous') {
      localStorage.setItem(SESSION_HINT_KEY, '1');
      api.refresh.mockResolvedValue({ accessToken: 't', accessTokenExpiresAt: 'x' });
      api.me.mockResolvedValue({ ...USER, profileComplete: who === 'complete' });
    }
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthApi, useValue: api },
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

    expect(url).toBe('/entrar');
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
    expect((await open('/perfil/editar')).url).toBe('/entrar');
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
    expect((await open('/atender')).url).toBe('/entrar');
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
    expect((await open('/atender/documentos')).url).toBe('/entrar');
  });

  it('sends someone with an incomplete profile from the documents step to the signup page', async () => {
    expect((await open('/atender/documentos', 'incomplete')).url).toBe('/cadastro');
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
});
