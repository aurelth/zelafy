import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { installMatchMedia } from '../../../../testing/match-media';
import { USER } from '../../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../../testing/auth-store-fake';
import { AuthStatus } from '../../../core/auth/auth.store';
import { PhoneTop } from './phone-top';

describe('PhoneTop', () => {
  const render = async (status: AuthStatus): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
      ],
    });
    const fixture = TestBed.createComponent(PhoneTop);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('is only for the phone: hidden from 768 px on, where the web header takes over', async () => {
    const top = await render('anonymous');

    expect(top.classList.contains('md:hidden')).toBe(true);
  });

  it('has the logo as a link home and the theme button', async () => {
    const top = await render('anonymous');

    expect(top.querySelector('a[aria-label^="Zelafy"]')?.getAttribute('href')).toBe('/');
    expect(top.querySelector('a zf-logo')).not.toBeNull();
    expect(top.querySelector('zf-theme-toggle')).not.toBeNull();
  });

  it('offers "Entrar" to someone who has not signed in', async () => {
    const top = await render('anonymous');
    const enter = top.querySelector('a[zfButton]')!;

    expect(textOf(enter)).toBe('Entrar');
    expect(enter.getAttribute('href')).toBe('/entrar');
    expect(enter.getAttribute('data-variant')).toBe('outline');
    expect(top.querySelector('a[aria-label="Notificações"]')).toBeNull();
  });

  it('shows the bell, which still goes to "Em breve", to someone who signed in', async () => {
    const top = await render('authenticated');

    expect(top.querySelector('a[aria-label="Notificações"]')?.getAttribute('href')).toBe(
      '/em-breve',
    );
    expect(textOf(top)).not.toContain('Entrar');
  });

  it('leaves the account area empty while the session is being read', async () => {
    const top = await render('unknown');

    expect(top.querySelector('a[zfButton]')).toBeNull();
    expect(top.querySelector('zf-theme-toggle')).not.toBeNull();
  });
});
