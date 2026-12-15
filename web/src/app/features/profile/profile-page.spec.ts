import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { USER } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { CurrentUser } from '../../core/auth/auth.models';
import { ProfilePage } from './profile-page';

describe('ProfilePage', () => {
  let auth: AuthStoreFake;

  const render = async (user: CurrentUser | null = USER): Promise<HTMLElement> => {
    installMatchMedia(false);
    auth = fakeAuthStore('authenticated', user);
    TestBed.configureTestingModule({ providers: [provideRouter([]), auth.provider] });
    const fixture = TestBed.createComponent(ProfilePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const card = (page: HTMLElement): HTMLElement => page.querySelector('section')!;

  it('has the title "Perfil" and nothing to edit', async () => {
    const page = await render();

    expect(textOf(page.querySelector('h1')!)).toBe('Perfil');
    expect(page.querySelector('input, textarea, select')).toBeNull();
  });

  it('shows who signed in: initials, name, masked phone and the role', async () => {
    const section = card(await render());

    expect(textOf(section)).toContain('MS');
    expect(textOf(section)).toContain('Marina Souza');
    expect(textOf(section)).toContain('(47) 9****-7766');
    expect([...section.querySelectorAll('li')].map(textOf)).toEqual(['Cliente']);
  });

  it.each<[CurrentUser['roles'], string[]]>([
    [['professional'], ['Profissional']],
    [
      ['client', 'professional'],
      ['Cliente', 'Profissional'],
    ],
    [[], []],
  ])('shows the roles %j as %j', async (roles, labels) => {
    const section = card(await render({ ...USER, roles }));

    expect([...section.querySelectorAll('li')].map(textOf)).toEqual(labels);
  });

  it('does not read the user again when it is already there', async () => {
    await render();

    expect(auth.loadUser).not.toHaveBeenCalled();
  });

  it('says "Sua conta" and tries to read the user again when the name did not come', async () => {
    const section = card(await render(null));

    expect(textOf(section)).toContain('Sua conta');
    expect(textOf(section)).toContain('Não deu para carregar seus dados agora.');
    expect(section.querySelector('li')).toBeNull();
    expect(section.querySelector('zf-icon')).not.toBeNull();
    expect(auth.loadUser).toHaveBeenCalledTimes(1);
  });

  it('has the legal texts and the support link, in this order', async () => {
    const links = [...(await render()).querySelectorAll('nav[aria-label="Informações"] a')].map(
      (a) => [textOf(a), a.getAttribute('href')],
    );

    expect(links).toEqual([
      ['Termos de Uso', '/termos-de-uso'],
      ['Política de Privacidade', '/politica-de-privacidade'],
      ['Fale com o suporte', 'mailto:suporte@zelafy.com'],
    ]);
  });

  it('signs out when "Sair" is pressed', async () => {
    const page = await render();
    const leave = [...page.querySelectorAll('main button')].find((b) => textOf(b) === 'Sair')!;

    leave.dispatchEvent(new MouseEvent('click', { bubbles: true }));

    expect(auth.signOut).toHaveBeenCalledTimes(1);
  });

  it('has the tab bar with "Perfil" as the current page, and the web header and footer', async () => {
    const page = await render();

    expect(page.querySelector('zf-tab-bar a[aria-current="page"]')?.textContent.trim()).toBe(
      'Perfil',
    );
    expect(page.querySelector('zf-site-header')).not.toBeNull();
    expect(page.querySelector('zf-site-footer')).not.toBeNull();
  });

  it('has its own theme button for the phone, hidden on the web where the header has it', async () => {
    const toggle = (await render()).querySelector('main zf-theme-toggle')!;

    expect(toggle.classList.contains('md:hidden')).toBe(true);
  });
});
