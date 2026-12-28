import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { USER } from '../../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../../testing/auth-store-fake';
import { CurrentUser } from '../../../core/auth/auth.models';
import { UserMenu } from './user-menu';

@Component({ template: '' })
class Page {}

describe('UserMenu', () => {
  let auth: AuthStoreFake;
  let fixture: ComponentFixture<UserMenu>;

  const render = async (user: CurrentUser | null = USER): Promise<HTMLElement> => {
    auth = fakeAuthStore('authenticated', user);
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: 'perfil', component: Page }]), auth.provider],
    });
    fixture = TestBed.createComponent(UserMenu);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const trigger = (menu: HTMLElement): HTMLButtonElement =>
    menu.querySelector<HTMLButtonElement>('button[aria-haspopup="menu"]')!;

  /** Abre o menu pelo botão e espera a tela assentar. */
  const open = async (menu: HTMLElement): Promise<void> => {
    trigger(menu).click();
    await fixture.whenStable();
  };

  it('shows the avatar with the initials and the first name, with the menu closed', async () => {
    const menu = await render();

    expect(textOf(trigger(menu))).toBe('MS Marina');
    expect(trigger(menu).getAttribute('aria-label')).toBe('Menu da conta de Marina');
    expect(trigger(menu).getAttribute('aria-expanded')).toBe('false');
    expect(menu.querySelector('[role="menu"]')).toBeNull();
  });

  it('opens on click and shows who signed in, "Meu perfil" and "Sair"', async () => {
    const menu = await render();

    await open(menu);

    expect(trigger(menu).getAttribute('aria-expanded')).toBe('true');
    const list = menu.querySelector('[role="menu"]')!;
    expect(list.getAttribute('aria-label')).toBe('Conta');
    expect(textOf(list)).toContain('Marina Souza');
    expect(textOf(list)).toContain('(47) 9****-7766');
    const items = [...list.querySelectorAll('[role="menuitem"]')];
    expect(items.map(textOf)).toEqual(['Meu perfil', 'Sair']);
    expect(items[0].getAttribute('href')).toBe('/perfil');
  });

  it('takes who serves to the panel of the professional', async () => {
    const menu = await render({ ...USER, roles: ['client', 'professional'] });

    await open(menu);

    const items = [...menu.querySelectorAll('[role="menuitem"]')];
    expect(items.map(textOf)).toEqual(['Painel do profissional', 'Meu perfil', 'Sair']);
    expect(items[0].getAttribute('href')).toBe('/painel');
  });

  it('turns the arrow up while open', async () => {
    const menu = await render();
    const arrow = (): string | null | undefined =>
      trigger(menu).querySelector('zf-icon:last-of-type path')?.getAttribute('d');

    expect(arrow()).toBe('M6 9l6 6 6-6');
    await open(menu);
    expect(arrow()).toBe('M6 15l6-6 6 6');
  });

  it('closes when the button is pressed again', async () => {
    const menu = await render();
    await open(menu);

    await open(menu);

    expect(menu.querySelector('[role="menu"]')).toBeNull();
  });

  it('closes with Escape and gives the focus back to the button', async () => {
    const menu = await render();
    await open(menu);
    menu.querySelector<HTMLElement>('[role="menuitem"]')!.focus();

    menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();

    expect(menu.querySelector('[role="menu"]')).toBeNull();
    expect(document.activeElement).toBe(trigger(menu));
  });

  it('closes when someone clicks outside of it, and stays open for a click inside', async () => {
    const menu = await render();
    await open(menu);

    menu.querySelector<HTMLElement>('[role="menu"] span')!.click();
    await fixture.whenStable();
    expect(menu.querySelector('[role="menu"]')).not.toBeNull();

    document.body.click();
    await fixture.whenStable();
    expect(menu.querySelector('[role="menu"]')).toBeNull();
  });

  it('closes when the focus leaves it', async () => {
    const menu = await render();
    await open(menu);

    menu
      .querySelector('[role="menuitem"]')!
      .dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: document.body }));
    await fixture.whenStable();

    expect(menu.querySelector('[role="menu"]')).toBeNull();
  });

  it('stays open while the focus moves between its own items', async () => {
    const menu = await render();
    await open(menu);
    const [first, second] = menu.querySelectorAll('[role="menuitem"]');

    first.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: second }));
    await fixture.whenStable();

    expect(menu.querySelector('[role="menu"]')).not.toBeNull();
  });

  it('closes after "Meu perfil" is chosen', async () => {
    const menu = await render();
    await open(menu);

    menu.querySelector<HTMLElement>('a[role="menuitem"]')!.click();
    await fixture.whenStable();

    expect(menu.querySelector('[role="menu"]')).toBeNull();
  });

  it('signs out and closes when "Sair" is pressed', async () => {
    const menu = await render();
    await open(menu);

    menu.querySelector<HTMLButtonElement>('button[role="menuitem"]')!.click();
    await fixture.whenStable();

    expect(auth.signOut).toHaveBeenCalledTimes(1);
    expect(menu.querySelector('[role="menu"]')).toBeNull();
  });

  it('says "Minha conta" with a person icon when the name did not come', async () => {
    const menu = await render(null);

    expect(textOf(trigger(menu))).toBe('Minha conta');
    expect(trigger(menu).getAttribute('aria-label')).toBe('Menu da conta');
    expect(trigger(menu).querySelectorAll('zf-icon')).toHaveLength(2);

    await open(menu);
    expect([...menu.querySelectorAll('[role="menuitem"]')].map(textOf)).toEqual([
      'Meu perfil',
      'Sair',
    ]);
  });

  it('says "Minha conta" in the open menu when the user has no name yet', async () => {
    const menu = await render({ ...USER, name: null });

    await open(menu);

    expect(textOf(menu.querySelector('[role="menu"]')!)).toContain('Minha conta');
    expect(textOf(menu.querySelector('[role="menu"]')!)).toContain('(47) 9****-7766');
  });
});
