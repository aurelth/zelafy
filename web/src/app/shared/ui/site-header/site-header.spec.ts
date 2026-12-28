import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { installMatchMedia } from '../../../../testing/match-media';
import { USER } from '../../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../../testing/auth-store-fake';
import { AuthStatus } from '../../../core/auth/auth.store';
import { SiteHeader } from './site-header';

@Component({ imports: [SiteHeader], template: `<zf-site-header [minimal]="minimal" />` })
class Host {
  minimal = false;
}

describe('SiteHeader', () => {
  const render = async (status: AuthStatus, minimal = false): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
      ],
    });
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.minimal = minimal;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const links = (element: HTMLElement, selector: string): [string, string | null][] =>
    [...element.querySelectorAll(selector)].map((a) => [textOf(a), a.getAttribute('href')]);

  it('is only for the web: hidden below 768 px', async () => {
    const header = (await render('anonymous')).querySelector('zf-site-header')!;

    expect(header.classList.contains('hidden')).toBe(true);
    expect(header.classList.contains('md:block')).toBe(true);
  });

  it('has the logo as a link back to the home page', async () => {
    const home = (await render('anonymous')).querySelector('header a[aria-label^="Zelafy"]')!;

    expect(home.getAttribute('href')).toBe('/');
    expect(home.querySelector('zf-logo')).not.toBeNull();
  });

  it('has the four shortcuts: "Como funciona", two places of the home page and "Para profissionais"', async () => {
    const element = await render('anonymous');

    expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('Principal');
    expect(links(element, 'nav a')).toEqual([
      ['Como funciona', '/como-funciona'],
      ['Orçamentos', '/#orcamentos'],
      ['Garantia', '/#garantia'],
      ['Para profissionais', '/para-profissionais'],
    ]);
  });

  it('has "Pedir orçamentos" and "Meus pedidos" in place of the two of the home page for someone who signed in', async () => {
    const element = await render('authenticated');

    expect(links(element, 'nav a')).toEqual([
      ['Como funciona', '/como-funciona'],
      ['Pedir orçamentos', '/pedir'],
      ['Meus pedidos', '/meus-pedidos'],
      ['Para profissionais', '/para-profissionais'],
    ]);
    // Os quatro não cabem numa linha abaixo de 1024 px.
    const last = element.querySelector('nav a:last-child')!;
    expect(last.classList.contains('max-lg:hidden')).toBe(true);
  });

  it('offers "Entrar" and "Criar conta" to someone who has not signed in', async () => {
    const element = await render('anonymous');

    expect(links(element, 'a[zfButton]')).toEqual([
      ['Entrar', '/entrar'],
      ['Criar conta', '/entrar'],
    ]);
    expect(element.querySelector('a[zfButton="outline"]')?.textContent).toBe('Entrar');
    expect(element.querySelector('a[zfButton="compact"]')?.textContent).toBe('Criar conta');
    expect(element.querySelector('zf-user-menu')).toBeNull();
  });

  it('shows the account menu to someone who signed in, and no "Entrar"', async () => {
    const element = await render('authenticated');

    expect(element.querySelector('zf-user-menu')).not.toBeNull();
    expect(element.querySelector('a[zfButton]')).toBeNull();
    expect(textOf(element)).not.toContain('Entrar');
  });

  it('leaves the account area empty while the session is being read', async () => {
    const element = await render('unknown');

    expect(element.querySelector('zf-user-menu')).toBeNull();
    expect(element.querySelector('a[zfButton]')).toBeNull();
    expect(element.querySelector('zf-theme-toggle')).not.toBeNull();
  });

  it('keeps only the logo and the theme button when minimal', async () => {
    const element = await render('authenticated', true);

    expect(element.querySelector('nav')).toBeNull();
    expect(element.querySelector('zf-user-menu')).toBeNull();
    expect(element.querySelector('zf-logo')).not.toBeNull();
    expect(element.querySelector('zf-theme-toggle')).not.toBeNull();
  });
});
