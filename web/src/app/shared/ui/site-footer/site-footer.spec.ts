import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { textOf } from '../../../../testing/auth-store-fake';
import { SiteFooter } from './site-footer';

describe('SiteFooter', () => {
  const render = async (
    inputs: { links?: boolean; webOnly?: boolean; note?: string } = {},
  ): Promise<HTMLElement> => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(SiteFooter);
    fixture.componentRef.setInput('links', inputs.links ?? false);
    fixture.componentRef.setInput('webOnly', inputs.webOnly ?? false);
    fixture.componentRef.setInput('note', inputs.note ?? '');
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('has only the name, with no notice about example data (the page is meant to persuade)', async () => {
    const footer = await render();

    const name = footer.querySelector('a')!;
    expect([textOf(name), name.getAttribute('href')]).toEqual(['zelafy', '/']);
    expect(name.getAttribute('aria-label')).toBe('Zelafy, voltar ao início');
    expect(textOf(footer)).toBe('zelafy');
  });

  it('is only for the web: hidden below 768 px', async () => {
    const footer = await render();

    expect(footer.classList.contains('hidden')).toBe(true);
    expect(footer.classList.contains('md:block')).toBe(true);
    expect(footer.querySelector('footer')).not.toBeNull();
  });

  describe('with the links, as on the presentation pages', () => {
    it('shows the Termos de Uso and the Política de Privacidade as links', async () => {
      const footer = await render({ links: true });
      const links = [...footer.querySelectorAll('nav a')].map((a) => [
        textOf(a),
        a.getAttribute('href'),
      ]);

      expect(footer.querySelector('nav')?.getAttribute('aria-label')).toBe('Documentos');
      expect(links).toEqual([
        ['Termos de Uso', '/termos-de-uso'],
        ['Política de Privacidade', '/politica-de-privacidade'],
      ]);
    });

    it('also shows on the phone, where the plain footer does not', async () => {
      const footer = await render({ links: true });

      expect(footer.classList.contains('block')).toBe(true);
      expect(footer.classList.contains('hidden')).toBe(false);
    });

    it('can keep the links and still be only for the web, as on the Home that has its own on the phone', async () => {
      const footer = await render({ links: true, webOnly: true });

      expect(footer.classList.contains('hidden')).toBe(true);
      expect(footer.classList.contains('md:block')).toBe(true);
      expect(footer.classList.contains('block')).toBe(false);
      expect([...footer.querySelectorAll('nav a')].map(textOf)).toEqual([
        'Termos de Uso',
        'Política de Privacidade',
      ]);
    });

    it('shows the notice when there is one', async () => {
      const note = 'Dados de exemplo: nomes, preços e avaliações são fictícios.';

      expect(textOf(await render({ links: true, note }))).toContain(note);
    });

    it('shows no notice when there is none', async () => {
      expect(textOf(await render({ links: true }))).not.toContain('Dados de exemplo');
    });

    it('keeps the links at least 44 px tall to touch', async () => {
      const footer = await render({ links: true });

      for (const link of footer.querySelectorAll('nav a')) {
        expect(link.classList.contains('min-h-11')).toBe(true);
      }
    });
  });
});
