import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { textOf } from '../../../../testing/auth-store-fake';
import { LegalLinks } from './legal-links';

describe('LegalLinks', () => {
  const render = async (): Promise<HTMLElement> => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(LegalLinks);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('links the terms and the privacy policy, in this order', async () => {
    const [terms, privacy] = (await render()).querySelectorAll('a');

    expect(textOf(terms)).toBe('Termos de Uso');
    expect(terms.getAttribute('href')).toBe('/termos-de-uso');
    expect(textOf(privacy)).toBe('Política de Privacidade');
    expect(privacy.getAttribute('href')).toBe('/politica-de-privacidade');
  });

  it('reads as "Termos de Uso e a Política de Privacidade"', async () => {
    expect(textOf(await render())).toBe('Termos de Uso e a Política de Privacidade');
  });

  it('opens both in a new tab, so what was typed is not lost', async () => {
    for (const link of (await render()).querySelectorAll('a')) {
      expect(link.target).toBe('_blank');
      expect(link.rel).toContain('noopener');
    }
  });

  it('makes each link reach 44 px to touch, without changing how it looks', async () => {
    for (const link of (await render()).querySelectorAll('a')) {
      expect(link.classList.contains('before:-inset-y-3.5')).toBe(true);
    }
  });
});
