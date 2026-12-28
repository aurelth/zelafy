import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { textOf } from '../../../../testing/auth-store-fake';
import { TabBar, TabName } from './tab-bar';

@Component({ imports: [TabBar], template: `<zf-tab-bar [active]="active" />` })
class Host {
  active: TabName = 'inicio';
}

describe('TabBar', () => {
  const render = async (active: TabName = 'inicio'): Promise<HTMLElement> => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.active = active;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('is only for the phone: hidden from 768 px on', async () => {
    expect((await render()).querySelector('zf-tab-bar')?.classList.contains('md:hidden')).toBe(
      true,
    );
  });

  it('has the four tabs, and the one that does not exist yet goes to "Em breve"', async () => {
    const element = await render();
    const tabs = [...element.querySelectorAll('nav a')].map((a) => [
      textOf(a),
      a.getAttribute('href'),
    ]);

    expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('Navegação principal');
    expect(tabs).toEqual([
      ['Início', '/'],
      ['Pedidos', '/meus-pedidos'],
      ['Mensagens', '/em-breve'],
      ['Perfil', '/perfil'],
    ]);
  });

  it.each<[TabName, string]>([
    ['inicio', 'Início'],
    ['pedidos', 'Pedidos'],
    ['perfil', 'Perfil'],
  ])('marks only the %s tab as the current page', async (active, label) => {
    const element = await render(active);
    const current = [...element.querySelectorAll('nav a[aria-current="page"]')];

    expect(current.map(textOf)).toEqual([label]);
    expect(current[0].classList.contains('text-link')).toBe(true);
    expect(element.querySelectorAll('nav a.text-ink-muted')).toHaveLength(3);
  });

  it('draws an icon on each tab, hidden from screen readers', async () => {
    const icons = (await render()).querySelectorAll('nav a zf-icon');

    expect(icons).toHaveLength(4);
    for (const icon of icons) {
      expect(icon.getAttribute('aria-hidden')).toBe('true');
    }
  });
});
