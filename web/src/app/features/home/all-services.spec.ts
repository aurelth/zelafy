import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { BLUMENAU, fakeAddressApi } from '../../../testing/address-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { CATALOG, fakeCatalog } from '../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeOrdersApi } from '../../../testing/order-fakes';
import { OrderDraft } from '../orders/order-draft';
import { HomePage } from './home-page';

@Component({ template: '' })
class Page {}

const HOMES = ['zf-home-web', 'zf-home-mobile'] as const;

describe('the services of the home page', () => {
  const open = async (total: number): Promise<HTMLElement> => {
    installMatchMedia(false);
    const more = Array.from({ length: total - CATALOG.categories.length }, (_, n) => ({
      ...CATALOG.categories[0],
      code: `extra-${n}`,
      name: `Extra ${n}`,
    }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'pedir', component: Page }]),
        fakeAuthStore('anonymous').provider,
        fakeCatalog({ ...CATALOG, categories: [...CATALOG.categories, ...more] }).provider,
        fakeAddressApi().provider,
        fakeOrdersApi().provider,
      ],
    });
    const fixture = TestBed.createComponent(HomePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };
  const cards = (page: HTMLElement, home: string): string[] =>
    [...page.querySelectorAll(`${home} button[aria-haspopup="dialog"]`)].map(textOf);

  it('are all there, with no "Ver todos", while they are nine', async () => {
    const page = await open(9);

    for (const home of HOMES) {
      expect(cards(page, home)).toHaveLength(9);
    }
    expect(page.querySelector('zf-all-services a')).toBeNull();
  });

  it('are the first nine when there are more, and "Ver todos" opens a blank order', async () => {
    const page = await open(12);
    const draft = TestBed.inject(OrderDraft);
    draft.start('electrical', 'electrical-shower', BLUMENAU);

    for (const home of HOMES) {
      expect(cards(page, home)).toHaveLength(9);
      expect(cards(page, home)[8]).toContain('Extra 2');
      expect(textOf(page.querySelector(`${home} zf-all-services a`)!)).toBe(
        'Ver todos os 12 serviços',
      );
    }

    page.querySelector<HTMLAnchorElement>('zf-home-mobile zf-all-services a')!.click();
    await new Promise((resolve) => setTimeout(resolve));

    expect(TestBed.inject(Router).url).toBe('/pedir');
    expect(draft.service()).toBeNull();
    expect(draft.search.postalCode()).toBe('');
  });
});
