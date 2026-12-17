import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { textOf } from '../../../testing/auth-store-fake';
import { AdminCard } from './admin-card';

describe('AdminCard', () => {
  const render = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(AdminCard);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('is a section named "Painel administrativo", with what the panel is for', async () => {
    const card = await render();

    expect(card.querySelector('section')!.getAttribute('aria-labelledby')).toBe('admin-title');
    expect(textOf(card.querySelector('#admin-title')!)).toBe('Painel administrativo');
    expect(textOf(card)).toContain(
      'Confira os cadastros dos profissionais e acompanhe o que precisa de atenção.',
    );
  });

  it('has the shield icon in a 44 px tile, hidden from screen readers', async () => {
    const icon = (await render()).querySelector('zf-icon')!;

    expect([...icon.querySelectorAll('path')].map((path) => path.getAttribute('d'))).toEqual([
      'M12 3l7 3v5c0 4.5-3 8-7 10-4-2-7-5.5-7-10V6z',
      'M9 12l2 2 4-4',
    ]);
    expect(icon.getAttribute('aria-hidden')).toBe('true');
    expect(icon.parentElement!.className).toContain('size-11');
  });

  it('has a primary button, a link to /admin', async () => {
    const button = (await render()).querySelector('a')!;

    expect(textOf(button)).toBe('Abrir painel administrativo');
    expect(button.getAttribute('href')).toBe('/admin');
    expect(button.className).toContain('h-[52px]');
  });
});
