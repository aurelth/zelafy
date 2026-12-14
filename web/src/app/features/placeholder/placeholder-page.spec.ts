import { jest } from '@jest/globals';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { USER } from '../../../testing/auth-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { PlaceholderPage } from './placeholder-page';

describe('PlaceholderPage', () => {
  const signOut = jest.fn<() => Promise<void>>().mockResolvedValue(undefined);

  const render = async (
    status: 'unknown' | 'anonymous' | 'authenticated',
    user: { name: string | null } | null = null,
  ): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthStore, useValue: { status: signal(status), user: signal(user), signOut } },
      ],
    });
    const fixture = TestBed.createComponent(PlaceholderPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  /** O botão de tema também é um botão: os testes de "Sair" olham só os outros. */
  const action = (page: HTMLElement): HTMLButtonElement | null =>
    page.querySelector('button:not([aria-label^="Mudar para o tema"])');

  const text = (page: HTMLElement): string => page.textContent.replace(/\s+/g, ' ').trim();

  beforeEach(() => {
    signOut.mockClear();
    installMatchMedia(false);
  });

  it('says the site is under construction', async () => {
    expect(text(await render('anonymous'))).toContain('Em construção');
  });

  it('offers "Entrar" to someone who has not signed in, and no greeting', async () => {
    const page = await render('anonymous');
    const link = page.querySelector('a');

    expect(link?.textContent).toBe('Entrar');
    expect(link?.getAttribute('href')).toBe('/entrar');
    expect(text(page)).not.toContain('Olá');
    expect(action(page)).toBeNull();
  });

  it('shows neither the greeting nor the buttons while the session is being read', async () => {
    const page = await render('unknown');

    expect(text(page)).not.toContain('Olá');
    expect(page.querySelector('a')).toBeNull();
    expect(action(page)).toBeNull();
  });

  it('greets the person by the first name and offers "Sair"', async () => {
    const page = await render('authenticated', USER);

    expect(text(page)).toContain('Olá, Marina');
    expect(text(page)).not.toContain('Souza');
    expect(action(page)?.textContent).toBe('Sair');
    expect(page.querySelector('a')).toBeNull();
  });

  it('signs out when "Sair" is pressed', async () => {
    const page = await render('authenticated', USER);

    action(page)!.click();

    expect(signOut).toHaveBeenCalledTimes(1);
  });

  it('has the theme button at the top right corner, also while the session is being read', async () => {
    const page = await render('unknown');
    const toggle = page.querySelector('zf-theme-toggle')!;

    expect(toggle.querySelector('button')?.getAttribute('aria-label')).toBe(
      'Mudar para o tema escuro',
    );
    for (const name of ['absolute', 'top-5', 'right-5', 'md:right-6']) {
      expect(toggle.classList.contains(name)).toBe(true);
    }
    expect(page.querySelector('main')!.classList.contains('relative')).toBe(true);
  });

  it.each([
    ['the name is not known yet', null],
    ['there is no user', { name: null }],
    ['the name is empty', { name: '' }],
  ])('greets without a name when %s', async (_case, user) => {
    const page = await render('authenticated', user);

    expect(text(page)).toContain('Olá!');
  });
});
