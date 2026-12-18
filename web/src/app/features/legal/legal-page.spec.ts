import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { installMatchMedia } from '../../../testing/match-media';
import { LegalPage } from './legal-page';

describe('LegalPage', () => {
  const render = async (title: string): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { title } } } },
      ],
    });
    const fixture = TestBed.createComponent(LegalPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it.each(['Termos de Uso', 'Política de Privacidade'])(
    'shows "%s" as the page title',
    async (title) => {
      const page = await render(title);

      expect(page.querySelector('h1')?.textContent).toBe(title);
    },
  );

  it('is marked as a test version and does not claim anything about data or rules', async () => {
    const page = await render('Termos de Uso');
    const text = page.textContent.replace(/\s+/g, ' ');

    expect(text).toContain('Versão de teste');
    expect(text).toContain('Este texto é provisório e existe só para testes do Zelafy.');
    expect(text).toContain('A versão final será publicada antes do lançamento.');
  });

  it('has the logo at the left and the theme button at the right of the top row', async () => {
    const page = await render('Termos de Uso');
    const row = page.querySelector('main > div')!;

    expect([...row.children].map((child) => child.tagName.toLowerCase())).toEqual([
      'zf-logo-link',
      'zf-theme-toggle',
    ]);
    expect(row.classList.contains('justify-between')).toBe(true);
    expect(row.querySelector('a zf-logo')).not.toBeNull();
    expect(row.querySelector('button')?.getAttribute('aria-label')).toBe(
      'Mudar para o tema escuro',
    );
  });

  it('has a way back to the home page', async () => {
    const page = await render('Termos de Uso');
    const links = [...page.querySelectorAll('a')].map((a) => a.getAttribute('href'));

    expect(links).toEqual(['/', '/']);
    expect(page.querySelector('a[zfButton]')?.textContent).toBe('Voltar ao início');
  });
});
