import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { NoAccessPage } from './no-access-page';

describe('NoAccessPage', () => {
  const render = async (): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [provideRouter([]), fakeAuthStore('authenticated').provider],
    });
    const fixture = TestBed.createComponent(NoAccessPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('says that the area is restricted, with the badge "Acesso restrito"', async () => {
    const page = await render();

    expect(textOf(page.querySelector('h1')!)).toBe('Esta área é só para a equipe do Zelafy');
    expect(textOf(page.querySelector('main')!)).toContain('Acesso restrito');
    expect(textOf(page.querySelector('main')!)).toContain(
      'A sua conta não tem acesso ao painel administrativo. Se você acha que isso é um engano, fale com o suporte.',
    );
  });

  it('points to the support by e-mail, in the brand color, bold and underlined', async () => {
    const link = [...(await render()).querySelectorAll('main p a')].find(
      (a) => textOf(a) === 'fale com o suporte',
    );

    expect(link?.getAttribute('href')).toBe('mailto:suporte@zelafy.com');
    expect(link?.className).toContain('text-link');
    expect(link?.className).toContain('font-bold');
    expect(link?.className).toContain('underline');
  });

  it('has a way back to the home page, as a link', async () => {
    const back = [...(await render()).querySelectorAll('main a')].find(
      (a) => textOf(a) === 'Voltar ao início',
    );

    expect(back?.getAttribute('href')).toBe('/');
    expect(back?.getAttribute('data-variant')).toBe('compact');
  });

  it('does not say who the team is nor how someone becomes an admin', async () => {
    const text = textOf(await render());

    expect(text).not.toMatch(/admin(?!istrativo)/i);
    expect(text).not.toMatch(/\d/);
  });

  it('has a minimal web header and the theme button in the phone top bar', async () => {
    const page = await render();
    const header = page.querySelector('zf-site-header')!;
    const top = page.querySelector('main > div')!;

    expect(header.querySelector('nav')).toBeNull();
    expect(header.querySelector('zf-user-menu')).toBeNull();
    expect(top.classList.contains('md:hidden')).toBe(true);
    expect(top.querySelector('zf-theme-toggle')).not.toBeNull();
  });
});
