import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { USER } from '../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { AuthStatus } from '../../core/auth/auth.store';
import { GUARANTEE } from '../../shared/content/guarantee';
import {
  CLIENT,
  CLIENT_FAQ,
  EXAMPLE_NOTE,
  PROFESSIONAL,
  PROFESSIONAL_FAQ,
  TRUST,
} from './how-it-works-content';
import { HowItWorksPage } from './how-it-works-page';

describe('HowItWorksPage', () => {
  const render = async (status: AuthStatus = 'anonymous'): Promise<HTMLElement> => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
      ],
    });
    const fixture = TestBed.createComponent(HowItWorksPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const hrefOf = (page: HTMLElement, label: string): string | null | undefined =>
    [...page.querySelectorAll('main a')].find((a) => textOf(a) === label)?.getAttribute('href');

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

    expect(textOf(page.querySelector('h1')!)).toBe(
      'Serviço combinado.Pagamento protegido.Trabalho bem feito.',
    );
    expect(page.querySelector('zf-user-menu')).not.toBeNull();
  });

  describe('the top', () => {
    it('says what the Zelafy does for both sides, in one heading', async () => {
      const page = await render();

      expect(page.querySelectorAll('h1')).toHaveLength(1);
      expect([...page.querySelectorAll('h1 span')].map(textOf)).toEqual([
        'Serviço combinado.',
        'Pagamento protegido.',
        'Trabalho bem feito.',
      ]);
      expect(textOf(page.querySelector('#topo')!)).toContain('confiança, combinado e pagamento.');
    });

    it('sends each button to its half of the page, on the same page', async () => {
      const page = await render();

      expect(hrefOf(page, 'Quero contratar um serviço')).toBe('/como-funciona#cliente');
      expect(hrefOf(page, 'Quero oferecer meus serviços')).toBe('/como-funciona#profissional');
      expect(page.querySelector('#cliente')).not.toBeNull();
      expect(page.querySelector('#profissional')).not.toBeNull();
    });

    it('shows an example service from the request to the released payment, with example data', async () => {
      const card = (await render()).querySelector('#topo ol')!;
      const steps = [...card.querySelectorAll('li')].map(textOf);

      expect(steps).toEqual([
        '✓ Pedido enviado com fotos e CEP',
        '✓ Orçamento aceito',
        '✓ Você paga pelo app e o valor fica guardado',
        '4 O serviço é realizado',
        '5 Você confirma e o valor é liberado',
      ]);
    });
  });

  describe('for those who need a service', () => {
    it('has the five steps, in order, each with its title and text', async () => {
      const cards = (await render()).querySelectorAll('#cliente zf-step-card');

      expect([...cards].map((card) => textOf(card.querySelector('h3')!))).toEqual(
        CLIENT.steps.map((step) => step.title),
      );
      expect([...cards].map((card) => textOf(card.querySelector('p')!))).toEqual(
        CLIENT.steps.map((step) => step.text),
      );
    });

    it('promises the guarantee in step 5 with the 30-day deadline', async () => {
      const step = (await render()).querySelectorAll('#cliente zf-step-card')[4];

      expect(textOf(step)).toContain(GUARANTEE.clientStep);
      expect(textOf(step)).toContain('em até 30 dias depois do serviço');
    });

    it('says the phone number is shared only after payment', async () => {
      expect(textOf((await render()).querySelector('#cliente')!)).toContain(
        'Seu telefone só é compartilhado depois do pagamento.',
      );
    });

    it('closes with a button to ask for quotes, which still goes to "Em breve"', async () => {
      const page = await render();

      expect(hrefOf(page, 'Pedir orçamentos')).toBe('/em-breve');
    });
  });

  describe('the trust band', () => {
    it('has the four commitments, with the Garantia Zelafy as decided', async () => {
      const items = (await render()).querySelectorAll('#confianca li');

      expect([...items].map((item) => textOf(item.querySelector('h3')!))).toEqual(
        TRUST.map((item) => item.title),
      );
      expect(textOf(items[2])).toContain(GUARANTEE.card);
    });

    it('gives each commitment an icon, and a star to the reviews', async () => {
      const items = (await render()).querySelectorAll('#confianca li');

      expect(
        [...items].map((item) => item.querySelector('zf-icon')?.getAttribute('ng-reflect-name')),
      ).toHaveLength(4);
      expect(items[3].querySelector('zf-icon')).toBeNull();
      expect(textOf(items[3].querySelector('span')!)).toBe('★');
    });
  });

  describe('for those who offer a service', () => {
    it('has the five steps, in order, each with its title and text', async () => {
      const cards = (await render()).querySelectorAll('#profissional zf-step-card');

      expect([...cards].map((card) => textOf(card.querySelector('h3')!))).toEqual(
        PROFESSIONAL.steps.map((step) => step.title),
      );
      expect([...cards].map((card) => textOf(card.querySelector('p')!))).toEqual(
        PROFESSIONAL.steps.map((step) => step.text),
      );
    });

    it('invites to become a professional, going to "Atender pelo Zelafy"', async () => {
      const page = await render();

      expect(hrefOf(page, 'Quero ser profissional Zelafy')).toBe('/atender');
    });

    it('lists what changes for the professional', async () => {
      const section = (await render()).querySelector('#profissional')!;
      const benefits = [...section.querySelectorAll('ul li')].map((item) =>
        textOf(item.querySelector('h4')!),
      );

      expect(textOf(section.querySelector(':scope > h3')!)).toBe('O que muda para você');
      expect(benefits).toEqual(PROFESSIONAL.benefits.map((benefit) => benefit.title));
    });
  });

  describe('the frequent questions', () => {
    it('has the clients on one side and the professionals on the other, five questions each', async () => {
      const section = (await render()).querySelector('#duvidas')!;
      const [clients, professionals] = section.querySelectorAll('zf-faq-list');

      expect(textOf(section.querySelector('h2')!)).toBe('Perguntas frequentes');
      expect([...clients.querySelectorAll('summary')].map(textOf)).toEqual(
        CLIENT_FAQ.map((item) => item.question),
      );
      expect([...professionals.querySelectorAll('summary')].map(textOf)).toEqual(
        PROFESSIONAL_FAQ.map((item) => item.question),
      );
      expect(CLIENT_FAQ).toHaveLength(5);
      expect(PROFESSIONAL_FAQ).toHaveLength(5);
    });

    it('answers the guarantee questions with the 30-day deadline', async () => {
      const section = (await render()).querySelector('#duvidas')!;

      expect(textOf(section)).toContain(GUARANTEE.clientFaq);
      expect(textOf(section)).toContain(GUARANTEE.professionalFaq);
    });
  });

  describe('the closing invitation', () => {
    it('offers both ways: ask for quotes (still "Em breve") or become a professional', async () => {
      const page = await render();

      expect(textOf(page.querySelector('main > section:last-of-type h2')!)).toBe(
        'Pronto para começar?',
      );
      expect(hrefOf(page, 'Quero ser profissional')).toBe('/atender');
      expect(page.querySelectorAll('main a[href="/em-breve"]').length).toBeGreaterThanOrEqual(2);
    });
  });

  describe('what the page does not say', () => {
    it('does not reveal the commission percentage (the repository is public)', async () => {
      expect(textOf(await render())).not.toMatch(/%/);
    });

    it('warns in the footer that the names, prices and reviews are examples', async () => {
      expect(textOf((await render()).querySelector('zf-site-footer')!)).toContain(EXAMPLE_NOTE);
      expect(EXAMPLE_NOTE).toBe('Dados de exemplo: nomes, preços e avaliações são fictícios.');
    });

    it('hides the drawings of the steps from the screen reader', async () => {
      const page = await render();
      const panels = page.querySelectorAll('zf-step-card [aria-hidden="true"].bg-surface-soft');

      expect(panels).toHaveLength(10);
    });
  });
});
