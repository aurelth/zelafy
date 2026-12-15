import { jest } from '@jest/globals';
import { ApplicationRef, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { USER } from '../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { AuthStatus } from '../../core/auth/auth.store';
import { SEARCH_FROM } from '../../shared/ui/select/select';
import { HomePage } from './home-page';
import { PROFESSIONALS, SERVICES } from './home-content';

@Component({ template: '' })
class Page {}

describe('HomePage', () => {
  const render = async (status: AuthStatus): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'em-breve', component: Page }]),
        fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
      ],
    });
    const fixture = TestBed.createComponent(HomePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const web = (page: HTMLElement): HTMLElement => page.querySelector('zf-home-web')!;
  const mobile = (page: HTMLElement): HTMLElement => page.querySelector('zf-home-mobile')!;
  const hrefs = (element: Element, selector: string): (string | null)[] =>
    [...element.querySelectorAll(selector)].map((a) => a.getAttribute('href'));

  it('keeps the web version from 768 px on and the phone version below it', async () => {
    const page = await render('anonymous');

    for (const name of ['hidden', 'md:block']) {
      expect(web(page).classList.contains(name)).toBe(true);
    }
    expect(mobile(page).classList.contains('md:hidden')).toBe(true);
    expect(page.querySelectorAll('main')).toHaveLength(1);
  });

  describe('on the web', () => {
    it('says what the site is for, with the request form', async () => {
      const page = web(await render('anonymous'));

      expect(textOf(page.querySelector('h1')!)).toBe(
        'O serviço que você precisa, com quem você pode confiar.',
      );
      expect(textOf(page)).toContain(
        'Encontre profissionais verificados, pague com proteção e conte com a garantia do serviço.',
      );
      const trigger = page.querySelector('zf-select .trigger')!;
      expect(page.querySelector('zf-select label')?.textContent).toBe('Serviço');
      expect(page.querySelector('zf-select label')?.getAttribute('for')).toBe(trigger.id);
      expect(textOf(trigger)).toBe('Escolha o serviço');
      expect(page.querySelector('label[for="home-cep"]')?.textContent).toBe('CEP');
      expect(page.querySelector('#home-cep')?.getAttribute('placeholder')).toBe('89010-000');
    });

    it('lists the six services to choose from, each with its icon and a line of support', async () => {
      const page = web(await render('anonymous'));

      page.querySelector<HTMLButtonElement>('zf-select .trigger')!.click();
      await TestBed.inject(ApplicationRef).whenStable();
      const rows = [...page.querySelectorAll('zf-select [role="option"]')];
      const part = (row: Element, selector: string): string => textOf(row.querySelector(selector)!);

      expect(rows.map((row) => part(row, '.option-name'))).toEqual(SERVICES.map((s) => s.name));
      expect(rows.map((row) => part(row, '.option-hint'))).toEqual(
        SERVICES.map((s) => s.pickerHint),
      );
      expect(rows.every((row) => row.querySelector('.tile zf-icon') !== null)).toBe(true);
    });

    it('has the search in the list, because there are more than five services', async () => {
      const page = web(await render('anonymous'));

      page.querySelector<HTMLButtonElement>('zf-select .trigger')!.click();
      await TestBed.inject(ApplicationRef).whenStable();

      const search = page.querySelector<HTMLInputElement>('zf-select .search-input')!;
      expect(search.getAttribute('aria-label')).toBe('Buscar serviço');
      expect(SERVICES.length).toBeGreaterThan(SEARCH_FROM);
    });

    it('shows the service chosen in the list in the field, and keeps it out of the request', async () => {
      const page = await render('anonymous');
      const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl');

      web(page).querySelector<HTMLButtonElement>('zf-select .trigger')!.click();
      await TestBed.inject(ApplicationRef).whenStable();
      web(page).querySelectorAll<HTMLButtonElement>('zf-select [role="option"]')[5].click();
      await TestBed.inject(ApplicationRef).whenStable();

      expect(textOf(web(page).querySelector('zf-select .trigger')!)).toBe('Pintura');
      expect(navigate).not.toHaveBeenCalled();
    });

    it('sends the request form to "Em breve" without keeping what was typed', async () => {
      const page = await render('anonymous');
      const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl');

      const submit = new Event('submit', { cancelable: true });
      web(page).querySelector('form')!.dispatchEvent(submit);

      expect(submit.defaultPrevented).toBe(true);
      expect(navigate).toHaveBeenCalledWith('/em-breve');
    });

    it('shows the six service cards, all going to "Em breve"', async () => {
      const page = web(await render('anonymous'));
      const cards = [...page.querySelectorAll('section:nth-of-type(2) a')];

      expect(cards.map((card) => textOf(card.querySelector('span:nth-of-type(2)')!))).toEqual(
        SERVICES.map((s) => s.name),
      );
      expect(hrefs(page, 'section:nth-of-type(2) a')).toEqual(SERVICES.map(() => '/em-breve'));
      expect(textOf(cards[3])).toContain('Visita com orçamento');
    });

    it('explains how it works in three numbered steps', async () => {
      const steps = [...web(await render('anonymous')).querySelectorAll('#como li')].map(textOf);

      expect(steps).toHaveLength(3);
      expect(steps[0]).toMatch(/^1\s*Peça orçamentos/);
      expect(steps[1]).toMatch(/^2\s*Contrate e pague pelo app/);
      expect(steps[2]).toMatch(/^3\s*Confirme e avalie/);
      expect(steps[1]).toContain('O profissional só recebe depois que o serviço é concluído.');
    });

    it('has the trust band with the three commitments, and no deadline for the guarantee', async () => {
      const band = web(await render('anonymous')).querySelector('#garantia')!;

      expect(textOf(band)).toContain('Profissional verificado');
      expect(textOf(band)).toContain('Pagamento protegido');
      expect(textOf(band)).toContain('Garantia Zelafy');
      expect(textOf(band)).toContain(
        'Se o serviço tiver defeito de execução, o profissional refaz sem custo.',
      );
      // Prazo e condições da garantia ainda são só proposta: a página não pode revelá-los.
      expect(textOf(band)).not.toMatch(/\d+\s*(dias|horas|meses)/);
    });

    it('shows the three example professionals, with the starting price', async () => {
      const cards = [
        ...web(await render('anonymous')).querySelectorAll('#profissionais .rounded-\\[20px\\]'),
      ];

      expect(cards).toHaveLength(PROFESSIONALS.length);
      for (const [n, pro] of PROFESSIONALS.entries()) {
        for (const part of [pro.name, pro.area, pro.distance, pro.rating, pro.services, pro.from]) {
          expect(textOf(cards[n])).toContain(part);
        }
      }
      expect(textOf(cards[0])).toContain('a partir de');
    });

    it('shows the example order of the top card, with the first step done', async () => {
      const section = web(await render('anonymous')).querySelector('section')!;
      const steps = [...section.querySelectorAll('ol li')].map(textOf);

      expect(textOf(section)).toContain('Troca de tomadas e luminárias');
      expect(textOf(section)).toContain('4,8 · 86 serviços · Documento verificado');
      expect(textOf(section)).toContain('R$ 380');
      expect(steps).toEqual([
        '✓ Você paga pelo app',
        '2 O serviço é realizado',
        '3 Você confirma e o valor é liberado',
      ]);
    });
  });

  describe('on the phone', () => {
    it('says the promise of the home and has the search box', async () => {
      const page = mobile(await render('anonymous'));

      expect(textOf(page.querySelector('h1')!)).toBe('Seu serviço em boas mãos.');
      expect(textOf(page)).toContain(
        'Compare orçamentos de profissionais verificados perto de você.',
      );
      const search = page.querySelector('input[type="search"]')!;
      expect(search.getAttribute('aria-label')).toBe('Buscar serviço');
      expect(search.getAttribute('placeholder')).toBe('Ex.: trocar chuveiro, pintar sala');
    });

    it('sends the search to "Em breve" without keeping what was typed', async () => {
      const page = await render('anonymous');
      const navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl');

      const submit = new Event('submit', { cancelable: true });
      mobile(page).querySelector('form')!.dispatchEvent(submit);

      expect(submit.defaultPrevented).toBe(true);
      expect(navigate).toHaveBeenCalledWith('/em-breve');
    });

    it('shows the six services in a grid, all going to "Em breve"', async () => {
      const grid = mobile(await render('anonymous')).querySelector('.grid')!;

      expect([...grid.querySelectorAll('a')].map(textOf)).toEqual(SERVICES.map((s) => s.name));
      expect(hrefs(grid, 'a')).toEqual(SERVICES.map(() => '/em-breve'));
    });

    it('has the protected payment card', async () => {
      expect(textOf(mobile(await render('anonymous')))).toContain(
        'Pagamento protegido O valor só é liberado ao profissional depois que você confirma o serviço.',
      );
    });

    it('shows two example professionals and "Ver todos" going to "Em breve"', async () => {
      const page = mobile(await render('anonymous'));
      const section = page.querySelector('section')!;

      expect(textOf(section.querySelector('h2')!)).toBe('Verificados perto de você');
      expect(textOf(section)).toContain('Rafael P.');
      expect(textOf(section)).toContain('Thiago A.');
      expect(textOf(section)).not.toContain('Luciano C.');
      expect(textOf(section)).toContain('4,8 · Documento verificado');
      const all = [...section.querySelectorAll('a')].find((a) => textOf(a) === 'Ver todos');
      expect(all?.getAttribute('href')).toBe('/em-breve');
    });

    it('offers "Entrar" in the top, and no tab bar, to someone who has not signed in', async () => {
      const page = await render('anonymous');
      const enter = [...mobile(page).querySelectorAll('a')].find((a) => textOf(a) === 'Entrar');

      expect(enter?.getAttribute('href')).toBe('/entrar');
      expect(page.querySelector('zf-tab-bar')).toBeNull();
      expect(mobile(page).querySelector('a[aria-label="Notificações"]')).toBeNull();
    });

    it('shows neither "Entrar" nor the bell while the session is being read', async () => {
      const page = await render('unknown');

      expect([...mobile(page).querySelectorAll('a')].some((a) => textOf(a) === 'Entrar')).toBe(
        false,
      );
      expect(mobile(page).querySelector('a[aria-label="Notificações"]')).toBeNull();
      expect(page.querySelector('zf-tab-bar')).toBeNull();
    });

    it('has the bell, going to "Em breve", and the tab bar for someone who signed in', async () => {
      const page = await render('authenticated');

      expect(mobile(page).querySelector('a[aria-label="Notificações"]')?.getAttribute('href')).toBe(
        '/em-breve',
      );
      expect([...mobile(page).querySelectorAll('a')].some((a) => textOf(a) === 'Entrar')).toBe(
        false,
      );
      const current = page.querySelector('zf-tab-bar a[aria-current="page"]');
      expect(current?.textContent.trim()).toBe('Início');
    });
  });

  describe('the account', () => {
    it('shows "Entrar" and "Criar conta" in the web header to someone who has not signed in', async () => {
      const header = (await render('anonymous')).querySelector('zf-site-header')!;

      expect([...header.querySelectorAll('a[zfButton]')].map(textOf)).toEqual([
        'Entrar',
        'Criar conta',
      ]);
    });

    it('shows the account menu in the web header to someone who signed in', async () => {
      const page = await render('authenticated');

      expect(page.querySelector('zf-site-header zf-user-menu')).not.toBeNull();
      expect(page.querySelector('zf-site-header a[zfButton]')).toBeNull();
    });
  });

  it('does not tell anywhere that the names, prices and ratings are examples: it is a page that persuades', async () => {
    const page = await render('anonymous');

    expect(textOf(page.querySelector('zf-site-footer')!)).toBe('zelafy');
    expect(textOf(page)).not.toMatch(/fictíci|dados de exemplo/i);
  });

  it('keeps room under the content for the tab bar, only for someone who signed in', async () => {
    const member = await render('authenticated');
    TestBed.resetTestingModule();
    const guest = await render('anonymous');

    expect(member.classList.contains('pb-[calc(76px+env(safe-area-inset-bottom)+24px)]')).toBe(
      true,
    );
    expect(guest.classList.contains('pb-6')).toBe(true);
  });
});
