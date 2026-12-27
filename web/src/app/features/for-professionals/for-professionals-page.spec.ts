import { textOf } from '../../../testing/auth-store-fake';
import { CATALOG } from '../../../testing/catalog-fakes';
import { hrefOf, renderPublicPage } from '../../../testing/public-page';
import { AuthStatus } from '../../core/auth/auth.store';
import { EXAMPLE_NOTE } from '../../shared/content/example-data';
import { GUARANTEE } from '../../shared/content/guarantee';
import {
  BENEFITS,
  EXAMPLE_PROFILE,
  FAQ,
  FINAL_CTA,
  HERO,
  START,
  professionalFaq,
} from './for-professionals-content';
import { ForProfessionalsPage } from './for-professionals-page';

describe('ForProfessionalsPage', () => {
  const render = (status: AuthStatus = 'anonymous'): Promise<HTMLElement> =>
    renderPublicPage(ForProfessionalsPage, status);

  it('has the web header, the phone top, the page and the footer with the legal links', async () => {
    const page = await render();

    expect(page.querySelector('zf-site-header')).not.toBeNull();
    expect(page.querySelector('zf-phone-top')).not.toBeNull();
    expect(page.querySelectorAll('main')).toHaveLength(1);
    expect(page.querySelector('zf-site-footer nav')).not.toBeNull();
    expect(page.querySelector('zf-tab-bar')).toBeNull();
  });

  it('works for someone who has signed in too, with the same content', async () => {
    const page = await render('authenticated');

    expect(textOf(page.querySelector('h1')!)).toBe(HERO.title);
    expect(page.querySelector('zf-user-menu')).not.toBeNull();
  });

  describe('the top', () => {
    it('has one heading that promises more clients and less chasing for payment', async () => {
      const page = await render();

      expect(page.querySelectorAll('h1')).toHaveLength(1);
      expect(textOf(page.querySelector('h1')!)).toBe(
        'Mais clientes de verdade. Menos correria atrás de pagamento.',
      );
      expect(textOf(page.querySelector('#topo')!)).toContain(HERO.text);
      expect(textOf(page.querySelector('#topo')!)).toContain(HERO.note);
    });

    it('invites to become a professional, going to "Atender pelo Zelafy", and to see how to start, on this page', async () => {
      const page = await render();

      expect(hrefOf(page, 'Quero ser profissional Zelafy')).toBe('/atender');
      expect(hrefOf(page, 'Ver como começar')).toBe('/para-profissionais#como');
      expect(page.querySelector('#como')).not.toBeNull();
    });

    it('shows an example profile, with the seal and a new request', async () => {
      const card = (await render()).querySelector('#topo .bg-panel')!;

      expect(textOf(card)).toContain(EXAMPLE_PROFILE.title);
      expect(textOf(card.querySelector('zf-chip.bg-verified')!)).toBe(EXAMPLE_PROFILE.badge);
      expect(textOf(card)).toContain(EXAMPLE_PROFILE.summary);
      expect([...card.querySelectorAll('ul li')].map(textOf)).toEqual([...EXAMPLE_PROFILE.tags]);
      expect(textOf(card)).toContain(EXAMPLE_PROFILE.request.name);
      expect(textOf(card)).toContain(EXAMPLE_PROFILE.request.button);
    });
  });

  describe('how to start', () => {
    it('has the four steps, in order, each with its number, title and text', async () => {
      const steps = (await render()).querySelectorAll('#como ol li');

      expect(START.steps).toHaveLength(4);
      expect([...steps].map((step) => textOf(step.querySelector('h3')!))).toEqual(
        START.steps.map((step) => step.title),
      );
      expect([...steps].map((step) => textOf(step.querySelector('p')!))).toEqual(
        START.steps.map((step) => step.text),
      );
      expect([...steps].map((step) => textOf(step.querySelector('span')!))).toEqual([
        '1',
        '2',
        '3',
        '4',
      ]);
    });

    it('tells the documents: four photos, JPG or PNG, up to 10 MB each', async () => {
      const page = await render();

      expect(textOf(page.querySelector('#como')!)).toContain('Quatro fotos pelo celular');
      expect(textOf(page.querySelector('#duvidas')!)).toContain(
        'Quatro fotos em JPG ou PNG, de até 10 MB cada',
      );
    });

    it('explains that the seal checks the documents, not the quality of the work', async () => {
      const note = textOf((await render()).querySelector('#como > div:last-child')!);

      expect(note).toBe(START.sealNote);
      expect(note).toContain('Ele não avalia a qualidade técnica do trabalho');
    });
  });

  describe('what changes for the professional', () => {
    it('lists the six reasons, in order, under their own heading', async () => {
      const section = (await render()).querySelector('main > section:nth-of-type(3)')!;

      expect(textOf(section.querySelector('h2')!)).toBe('O que muda para você');
      expect([...section.querySelectorAll('ul li h3')].map(textOf)).toEqual(
        BENEFITS.map((benefit) => benefit.title),
      );
      expect(BENEFITS).toHaveLength(6);
    });

    it('states the 30-day deadline of the guarantee and the rule against paying outside', async () => {
      const text = textOf((await render()).querySelector('main > section:nth-of-type(3)')!);

      expect(text).toContain('Defeito de execução em até 30 dias? Você refaz sem custo');
      expect(text).toContain('Pagar ou combinar por fora tira a proteção');
    });
  });

  describe('the frequent questions', () => {
    it('has the eight questions, four in each column, with only the first open', async () => {
      const section = (await render()).querySelector('#duvidas')!;
      const [first, second] = section.querySelectorAll('zf-faq-list');

      expect(textOf(section.querySelector('h2')!)).toBe('Perguntas frequentes');
      expect(FAQ).toHaveLength(8);
      expect([...first.querySelectorAll('summary')].map(textOf)).toEqual(
        FAQ.slice(0, 4).map((item) => item.question),
      );
      expect([...second.querySelectorAll('summary')].map(textOf)).toEqual(
        FAQ.slice(4).map((item) => item.question),
      );
      expect([...section.querySelectorAll('details')].map((details) => details.open)).toEqual([
        true,
        false,
        false,
        false,
        false,
        false,
        false,
        false,
      ]);
    });

    it('answers the complaint question with the 30-day guarantee', async () => {
      expect(textOf((await render()).querySelector('#duvidas')!)).toContain(
        GUARANTEE.professionalFaq,
      );
    });

    it('names the six cities of the start', async () => {
      const text = textOf((await render()).querySelector('#duvidas')!);

      for (const city of [
        'Blumenau',
        'Florianópolis',
        'Balneário Camboriú',
        'Itapema',
        'Joinville',
        'Itajaí',
      ]) {
        expect(text).toContain(city);
      }
    });
  });

  it('answers about the cities without naming any while the catalog does not come', () => {
    const answer = (cities: Parameters<typeof professionalFaq>[0]) =>
      professionalFaq(cities).find((item) => item.question === 'Em quais cidades posso atuar?')
        ?.answer;

    expect(answer([])).toMatch(/^O Zelafy começa por cidades de Santa Catarina e amplia/);
    expect(answer(CATALOG.cities.slice(0, 2))).toMatch(
      /^O Zelafy começa por Blumenau e Florianópolis, e amplia/,
    );
  });

  describe('the closing invitation', () => {
    it('offers to become a professional or to see how the Zelafy works', async () => {
      const page = await render();
      const section = page.querySelector('main > section:last-of-type')!;

      expect(textOf(section.querySelector('h2')!)).toBe(FINAL_CTA.title);
      expect(hrefOf(page, FINAL_CTA.primaryButton)).toBe('/atender');
      expect(hrefOf(page, FINAL_CTA.secondaryButton)).toBe('/como-funciona');
    });
  });

  describe('what the page does not say', () => {
    it('does not reveal the commission percentage (the repository is public)', async () => {
      expect(textOf(await render())).not.toMatch(/%/);
    });

    it('warns in the footer that the example data is fictitious', async () => {
      expect(textOf((await render()).querySelector('zf-site-footer')!)).toContain(EXAMPLE_NOTE);
    });
  });
});
