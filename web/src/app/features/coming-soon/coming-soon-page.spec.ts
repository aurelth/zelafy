import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { ComingSoonPage } from './coming-soon-page';

describe('ComingSoonPage', () => {
  const render = async (): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [provideRouter([]), fakeAuthStore('anonymous').provider],
    });
    const fixture = TestBed.createComponent(ComingSoonPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('says that this part is being prepared, without promising a date', async () => {
    const page = await render();

    expect(textOf(page.querySelector('h1')!)).toBe('Estamos preparando esta parte');
    expect(textOf(page.querySelector('main')!)).toContain('Em breve');
    expect(textOf(page.querySelector('main')!)).toContain(
      'Ela ainda não está disponível. Enquanto isso, você pode voltar ao início.',
    );
    expect(textOf(page)).not.toMatch(/\d/);
  });

  it('has a way back to the home page, as a link', async () => {
    const back = [...(await render()).querySelectorAll('main a')].find(
      (a) => textOf(a) === 'Voltar ao início',
    );

    expect(back?.getAttribute('href')).toBe('/');
    expect(back?.getAttribute('data-variant')).toBe('compact');
  });

  it('has a minimal web header: the logo and the theme button, no shortcuts and no account', async () => {
    const header = (await render()).querySelector('zf-site-header')!;

    expect(header.querySelector('nav')).toBeNull();
    expect(header.querySelector('zf-user-menu')).toBeNull();
    expect(header.querySelector('a[zfButton]')).toBeNull();
    expect(header.querySelector('zf-theme-toggle')).not.toBeNull();
  });

  it('has the logo as a link home and the theme button in the phone top bar', async () => {
    const top = (await render()).querySelector('main > div')!;

    expect(top.classList.contains('md:hidden')).toBe(true);
    expect(
      top.querySelector('a[aria-label="Zelafy, voltar ao início"]')?.getAttribute('href'),
    ).toBe('/');
    expect(top.querySelector('zf-theme-toggle')).not.toBeNull();
  });
});
