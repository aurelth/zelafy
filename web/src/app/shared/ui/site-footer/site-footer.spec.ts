import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { SiteFooter } from './site-footer';

describe('SiteFooter', () => {
  const render = async (): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(SiteFooter);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('has only the name, with no notice about example data (the page is meant to persuade)', async () => {
    const footer = await render();

    expect([...footer.querySelectorAll('span')].map(textOf)).toEqual(['zelafy']);
    expect(textOf(footer)).toBe('zelafy');
  });

  it('is only for the web: hidden below 768 px', async () => {
    const footer = await render();

    expect(footer.classList.contains('hidden')).toBe(true);
    expect(footer.classList.contains('md:block')).toBe(true);
    expect(footer.querySelector('footer')).not.toBeNull();
  });
});
