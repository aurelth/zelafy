import { jest } from '@jest/globals';
import { ApplicationRef, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { USER } from '../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { CATALOG, CURITIBA, CatalogFake, fakeCatalog } from '../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { AuthStatus } from '../../core/auth/auth.store';
import { GUARANTEE } from '../../shared/content/guarantee';
import { SEARCH_FROM } from '../../shared/ui/select/select';
import { HomePage } from './home-page';
import { DISCOVER, FOR_PROFESSIONALS, QUOTES, homeFaq } from './home-content';

@Component({ template: '' })
class Page {}

const SERVICES = CATALOG.categories;
const QUESTIONS = homeFaq(CATALOG.cities).map((item) => item.question);

describe('HomePage', () => {
  let catalog: CatalogFake;

  const render = async (
    status: AuthStatus,
    state: Parameters<typeof fakeCatalog>[0] = CATALOG,
  ): Promise<HTMLElement> => {
    catalog = fakeCatalog(state);
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'em-breve', component: Page }]),
        fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
        catalog.provider,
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

  /** Um rodapé com o nome e os dois documentos legais, na ordem e com os destinos certos. */
  const expectNameAndLegalLinks = (footer: Element): void => {
    expect(textOf(footer.querySelector('span')!)).toBe('zelafy');
    expect(
      [...footer.querySelectorAll('nav[aria-label="Documentos"] a')].map((a) => [
        textOf(a),
        a.getAttribute('href'),
      ]),
    ).toEqual([
      ['Termos de Uso', '/termos-de-uso'],
      ['Política de Privacidade', '/politica-de-privacidade'],
    ]);
  };

  /** Os três orçamentos de exemplo aparecem na ilustração, cada um com nome, prazo e preço. */
  const expectQuotes = (illustration: Element): void => {
    for (const quote of QUOTES.items) {
      for (const part of [quote.name, `prazo: ${quote.deadline}`, quote.price]) {
        expect(textOf(illustration)).toContain(part);
      }
    }
  };

  /** A ilustração não é para clicar: nada nela recebe clique ou foco, e o desenho diz isso nas classes. */
  const expectNotClickable = (illustration: Element): void => {
    expect(illustration.getAttribute('aria-label')).toBe(QUOTES.label);
    for (const name of ['pointer-events-none', 'cursor-default', 'select-none']) {
      expect(illustration.classList.contains(name)).toBe(true);
    }
    expect(
      illustration.querySelectorAll('a, button, input, select, textarea, [tabindex]'),
    ).toHaveLength(0);
    expect(illustration.querySelector('zf-icon[name="chevron-right"]')).toBeNull();
  };

  it('keeps the web version from 768 px on and the phone version below it', async () => {
    const page = await render('anonymous');

    for (const name of ['hidden', 'md:block']) {
      expect(web(page).classList.contains(name)).toBe(true);
    }
    expect(mobile(page).classList.contains('md:hidden')).toBe(true);
    expect(page.querySelectorAll('main')).toHaveLength(1);
  });

  it('reads the catalog when it opens', async () => {
    await render('anonymous');

    expect(catalog.load).toHaveBeenCalledTimes(1);
  });

  it('keeps the place of the cards while the catalog is on its way, hidden from screen readers', async () => {
    const page = await render('anonymous', 'loading');

    for (const home of [web(page), mobile(page)]) {
      expect(home.querySelectorAll('.animate-pulse[aria-hidden="true"]')).toHaveLength(6);
      expect(home.querySelector('zf-services-missing')).toBeNull();
      expect(textOf(home)).toContain('Estamos começando por cidades de Santa Catarina.');
    }

    catalog.become(CATALOG);
    await TestBed.inject(ApplicationRef).whenStable();
    expect(page.querySelector('.animate-pulse')).toBeNull();
  });

  it('says so and lets the person try again when the catalog did not come, keeping the rest of the page', async () => {
    const page = await render('anonymous', 'failed');

    for (const home of [web(page), mobile(page)]) {
      const missing = home.querySelector('zf-services-missing')!;
      expect(textOf(missing.querySelector('[role="alert"]')!)).toBe(
        'Não deu para carregar os serviços agora.',
      );
      missing.querySelector('button')!.click();
      expect(home.querySelector('.animate-pulse')).toBeNull();
      expect(textOf(home)).toContain('Assim chega o seu orçamento');
    }
    // Uma leitura ao abrir e uma de cada "Tentar de novo".
    expect(catalog.load).toHaveBeenCalledTimes(3);
  });

  it('takes the cities of the answer from the catalog, with the states once one is outside Santa Catarina', () => {
    const answer = (cities: Parameters<typeof homeFaq>[0]) => homeFaq(cities).at(-1)?.answer;

    expect(answer(CATALOG.cities.slice(0, 2))).toBe(
      'Estamos começando por Blumenau e Florianópolis, em Santa Catarina.',
    );
    expect(answer([CATALOG.cities[0], CURITIBA])).toBe(
      'Estamos começando por Blumenau (SC) e Curitiba (PR).',
    );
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
      expect(rows.map((row) => part(row, '.option-hint'))).toEqual([
        'Instalação, limpeza e manutenção',
        'Montagem de móveis, prateleiras e suportes e pequenos reparos',
        'Residencial, pós-obra e estofados',
        'Tomadas e interruptores, chuveiro e luminárias',
        'Vazamentos, torneiras e registros e desentupimentos',
        'Paredes e tetos e portas e janelas',
      ]);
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
      expect(cards.every((card) => textOf(card).endsWith('Pedir orçamento'))).toBe(true);
      expect(textOf(cards[3])).toContain('O cartão de Elétrica.');
    });

    it('explains how it works in three numbered steps', async () => {
      const steps = [...web(await render('anonymous')).querySelectorAll('#como li')].map(textOf);

      expect(steps).toHaveLength(3);
      expect(steps[0]).toMatch(/^1\s*Peça orçamentos/);
      expect(steps[1]).toMatch(/^2\s*Contrate e pague pelo app/);
      expect(steps[2]).toMatch(/^3\s*Confirme e avalie/);
      expect(steps[1]).toContain('O profissional só recebe depois que o serviço é concluído.');
    });

    it('has the trust band with the three commitments, and the 30-day guarantee', async () => {
      const band = web(await render('anonymous')).querySelector('#garantia')!;

      expect(textOf(band)).toContain('Profissional verificado');
      expect(textOf(band)).toContain('Pagamento protegido');
      expect(textOf(band)).toContain('Garantia Zelafy');
      // O prazo de 30 dias foi decidido em 2026-12-18; o texto mora em um lugar só (shared/content/guarantee.ts).
      expect(textOf(band)).toContain(
        'Defeito de execução em até 30 dias depois do serviço? O profissional refaz sem custo.',
      );
      expect(textOf(band)).toContain(GUARANTEE.card);
    });

    it('shows how the quotes arrive: three answers to the same request, each with price and deadline', async () => {
      const section = web(await render('anonymous')).querySelector('#orcamentos')!;
      const illustration = section.querySelector('[role="img"]')!;

      expect(textOf(section.querySelector('h2')!)).toBe('Assim chega o seu orçamento');
      expect(textOf(section)).toContain(
        'Profissionais verificados respondem ao seu pedido com preço e prazo. Você compara e escolhe quem contratar.',
      );
      expect(textOf(illustration)).toContain('Troca de tomadas e luminárias');
      expect(textOf(illustration)).toContain('3 orçamentos');
      expectQuotes(illustration);
      expect(textOf(illustration)).toContain('Verificado');
      expect(QUOTES.items).toHaveLength(3);
    });

    it('writes "Verificado" in the green of the seal, on the web and on the phone', async () => {
      const page = await render('anonymous');

      for (const home of [web(page), mobile(page)]) {
        const seals = [...home.querySelectorAll('b.text-on-verified')].map(textOf);
        expect(seals).toEqual(QUOTES.items.map(() => 'Verificado'));
        expect(home.querySelectorAll('zf-icon.text-on-verified')).toHaveLength(seals.length);
      }
    });

    it('draws the example quotes as an illustration, not as something to click', async () => {
      const illustration = web(await render('anonymous')).querySelector<HTMLElement>(
        '#orcamentos [role="img"]',
      )!;

      expectNotClickable(illustration);
    });

    it('does not invent ratings, counts of services or distances for the example quotes', async () => {
      const page = web(await render('anonymous'));
      const illustration = textOf(page.querySelector('#orcamentos [role="img"]')!);

      expect(illustration).not.toMatch(/\d[,.]\d|\bkm\b|serviços|avalia/i);
      expect(textOf(page)).not.toMatch(/4,8|86 serviços|estão na (nossa )?plataforma/i);
      expect(page.querySelector('#profissionais')).toBeNull();
    });

    it('lists what the client gets and has one way to ask for quotes, going to "Em breve"', async () => {
      const section = web(await render('anonymous')).querySelector('#orcamentos')!;
      const points = [...section.querySelectorAll('ul li')].map(textOf);

      expect(points).toEqual([
        'Preço e prazo antes de contratar',
        'Você compara e escolhe',
        'Pagamento protegido até você confirmar',
      ]);
      const links = [...section.querySelectorAll('a')];
      expect(links.map(textOf)).toEqual(['Pedir meus orçamentos']);
      expect(links[0].getAttribute('href')).toBe('/em-breve');
    });

    it('answers the frequent questions only with what is already approved, and says nothing about cost', async () => {
      const section = web(await render('anonymous')).querySelector('#duvidas')!;
      const questions = [...section.querySelectorAll('h3')].map(textOf);

      expect(textOf(section.querySelector('h2')!)).toBe('Perguntas frequentes');
      expect(questions).toEqual(QUESTIONS);
      expect(questions).toEqual([
        'Como o meu pagamento fica protegido?',
        'Como os profissionais são verificados?',
        'E se o serviço tiver defeito?',
        'Em quais cidades o Zelafy funciona?',
      ]);
      expect(textOf(section)).toContain(
        'Estamos começando por Blumenau, Florianópolis, Balneário Camboriú, Itapema, Joinville e Itajaí, em Santa Catarina.',
      );
      expect(textOf(section)).toContain(
        'Se houver defeito de execução em até 30 dias depois do serviço, o profissional refaz sem custo. É a Garantia Zelafy.',
      );
      expect(textOf(section)).toContain(GUARANTEE.homeFaq);
      // A cobrança ainda não foi decidida: a página não fala de custo, comissão nem taxa.
      expect(textOf(section)).not.toMatch(/quanto custa|comiss|taxa/i);
    });

    it('invites professionals, with a button going to "Atender pelo Zelafy"', async () => {
      const section = web(await render('anonymous')).querySelector('#para-profissionais')!;
      const button = section.querySelector('a')!;

      expect(textOf(section.querySelector('h2')!)).toBe(FOR_PROFESSIONALS.title);
      expect(textOf(section)).toContain(FOR_PROFESSIONALS.text);
      expect(textOf(button)).toBe('Quero atender pelo Zelafy');
      expect(button.getAttribute('href')).toBe('/atender');
    });

    it('keeps the sections in order: how it works, quotes, trust, questions, professionals', async () => {
      const page = web(await render('anonymous'));

      expect([...page.querySelectorAll('section[id]')].map((section) => section.id)).toEqual([
        'como',
        'orcamentos',
        'garantia',
        'duvidas',
        'para-profissionais',
      ]);
    });

    it('shows the example order of the top card, with the first step done', async () => {
      const section = web(await render('anonymous')).querySelector('section')!;
      const steps = [...section.querySelectorAll('ol li')].map(textOf);

      expect(textOf(section)).toContain('Troca de tomadas e luminárias');
      expect(textOf(section)).toContain('Rafael P.');
      expect(textOf(section)).toContain('Documento verificado');
      expect(textOf(section)).not.toMatch(/4,8|86 serviços/);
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

    it('links the logo of the top to the home page', async () => {
      const logo = mobile(await render('anonymous')).querySelector(
        'a[aria-label="Zelafy, voltar ao início"]',
      );

      expect(logo?.getAttribute('href')).toBe('/');
      expect(logo?.querySelector('zf-logo')).not.toBeNull();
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

    it('shows how the quotes arrive, as an illustration that cannot be clicked', async () => {
      const page = mobile(await render('anonymous'));
      const illustration = page.querySelector<HTMLElement>('section [role="img"]')!;

      expect(
        textOf([...page.querySelectorAll('h2')].find((h2) => textOf(h2).startsWith('Assim'))!),
      ).toBe('Assim chega o seu orçamento');
      expect(textOf(page)).toContain(
        'Profissionais verificados respondem com preço e prazo. Você compara e escolhe quem contratar.',
      );
      expectQuotes(illustration);
      expectNotClickable(illustration);
      expect(illustration.textContent).not.toMatch(/\d[,.]\d|\bkm\b|serviços|avalia/i);
    });

    it('asks for quotes with one button going to "Em breve", and no "Ver todos"', async () => {
      const page = mobile(await render('anonymous'));
      const ask = [...page.querySelectorAll('a')].find(
        (a) => textOf(a) === 'Pedir meus orçamentos',
      );

      expect(ask?.getAttribute('href')).toBe('/em-breve');
      expect([...page.querySelectorAll('a')].some((a) => textOf(a) === 'Ver todos')).toBe(false);
      expect(textOf(page)).not.toContain('Verificados perto de você');
      expect(textOf(page)).not.toMatch(/4,8|estão na (nossa )?plataforma/i);
    });

    it('has the frequent questions and the invitation to professionals, after the protected payment card', async () => {
      const page = mobile(await render('anonymous'));
      const headings = [...page.querySelectorAll('h2')].map(textOf);

      expect([...page.querySelectorAll('h3')].map(textOf)).toEqual(QUESTIONS);
      expect(textOf(page)).toContain(
        'Estamos começando por Blumenau, Florianópolis, Balneário Camboriú, Itapema, Joinville e Itajaí, em Santa Catarina.',
      );
      expect(textOf(page)).not.toMatch(/quanto custa|comiss|taxa/i);
      expect(headings).toEqual([
        'Assim chega o seu orçamento',
        'Perguntas frequentes',
        FOR_PROFESSIONALS.title,
        DISCOVER.eyebrow,
      ]);
      const join = [...page.querySelectorAll('a')].find(
        (a) => textOf(a) === FOR_PROFESSIONALS.button,
      );
      expect(join?.getAttribute('href')).toBe('/atender');
      expect(textOf(page).indexOf('Pagamento protegido')).toBeLessThan(
        textOf(page).indexOf('Perguntas frequentes'),
      );
    });

    it('ends with the name and the legal links in a footer for someone who has not signed in, and without it for a member', async () => {
      const guest = mobile(await render('anonymous'));
      expectNameAndLegalLinks(guest.querySelector('footer')!);
      expect(guest.lastElementChild?.tagName).toBe('ZF-SITE-FOOTER');

      TestBed.resetTestingModule();
      expect(mobile(await render('authenticated')).querySelector('footer')).toBeNull();
    });

    it('invites someone who has not signed in to know the site, with one card for each presentation page', async () => {
      const guest = mobile(await render('anonymous'));
      const section = [...guest.querySelectorAll('section')].find(
        (candidate) => textOf(candidate.querySelector('h2') ?? candidate) === DISCOVER.eyebrow,
      )!;
      const cards = [...section.querySelectorAll('a')];

      expect(cards.map((card) => card.getAttribute('href'))).toEqual([
        '/como-funciona',
        '/para-profissionais',
      ]);
      expect(cards.map((card) => textOf(card))).toEqual(
        DISCOVER.links.map((link) => `${link.title}${link.text}`),
      );
      expect(cards.every((card) => card.querySelectorAll('zf-icon').length === 2)).toBe(true);
      expect(cards.every((card) => card.classList.contains('min-h-21'))).toBe(true);
    });

    it('puts the invitation after the invitation to professionals and before the footer', async () => {
      const guest = mobile(await render('anonymous'));
      const order = [...guest.children].map((child) => child.tagName.toLowerCase());

      expect(order.slice(-3)).toEqual(['section', 'section', 'zf-site-footer']);
      expect(textOf(guest.children[guest.children.length - 2].querySelector('h2')!)).toBe(
        DISCOVER.eyebrow,
      );
    });

    it('colors the square of each card: blue for how it works, yellow for professionals', async () => {
      const guest = mobile(await render('anonymous'));
      const tiles = [...guest.querySelectorAll('section a > span:first-child')];

      expect(tiles.map((tile) => tile.classList.contains('bg-surface-soft'))).toEqual([
        true,
        false,
      ]);
      expect(tiles.map((tile) => tile.classList.contains('bg-accent-soft'))).toEqual([false, true]);
    });

    it('does not show the invitation to someone who signed in, who has the tab bar', async () => {
      const member = mobile(await render('authenticated'));

      expect(textOf(member)).not.toContain(DISCOVER.eyebrow);
      expect(member.querySelector('a[href="/como-funciona"]')).toBeNull();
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

  describe('the web footer', () => {
    const footerOf = (page: HTMLElement): HTMLElement =>
      page.querySelector('main + zf-site-footer')!;

    it.each<AuthStatus>(['anonymous', 'authenticated'])(
      'has the name and the Termos de Uso and Política de Privacidade links for someone who is %s',
      async (status) => {
        expectNameAndLegalLinks(footerOf(await render(status)));
      },
    );

    it('is only for the web, so the phone never shows two footers', async () => {
      const page = await render('anonymous');
      const footer = footerOf(page);

      expect(footer.classList.contains('hidden')).toBe(true);
      expect(footer.classList.contains('md:block')).toBe(true);
      expect(page.querySelectorAll('zf-site-footer')).toHaveLength(2);
      expect(mobile(page).querySelectorAll('zf-site-footer')).toHaveLength(1);
    });
  });

  it('does not tell anywhere that the names, prices and ratings are examples: it is a page that persuades', async () => {
    const page = await render('anonymous');

    expect(textOf(page.querySelector('main + zf-site-footer')!)).not.toMatch(/exemplo|fictíci/i);
    expect(textOf(page)).not.toMatch(/fictíci|dados de exemplo/i);
    expect(textOf(page)).not.toMatch(/estão na (nossa )?plataforma/i);
  });

  it('keeps room under the content for the tab bar, only for someone who signed in', async () => {
    const member = await render('authenticated');
    TestBed.resetTestingModule();
    const guest = await render('anonymous');
    TestBed.resetTestingModule();
    const reading = await render('unknown');

    expect(member.classList.contains('pb-[calc(76px+env(safe-area-inset-bottom)+24px)]')).toBe(
      true,
    );
    // Quem não entrou termina a página no rodapé: não sobra espaço embaixo dele.
    expect(guest.classList.contains('pb-6')).toBe(false);
    expect(reading.classList.contains('pb-6')).toBe(true);
  });
});
