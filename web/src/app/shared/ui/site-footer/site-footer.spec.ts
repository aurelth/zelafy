import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { EXAMPLE_NOTICE, SiteFooter } from './site-footer';

describe('SiteFooter', () => {
  const render = async (): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(SiteFooter);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('has the name and tells that the names, prices and ratings are examples', async () => {
    const footer = await render();

    expect([...footer.querySelectorAll('span')].map(textOf)).toEqual(['zelafy', EXAMPLE_NOTICE]);
    expect(EXAMPLE_NOTICE).toBe('Dados de exemplo: nomes, preços e avaliações são fictícios.');
  });

  it('is only for the web: hidden below 768 px', async () => {
    const footer = await render();

    expect(footer.classList.contains('hidden')).toBe(true);
    expect(footer.classList.contains('md:block')).toBe(true);
    expect(footer.querySelector('footer')).not.toBeNull();
  });
});
