import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AddressFake, BLUMENAU, fakeAddressApi } from '../../../testing/address-fakes';
import { USER, apiFailure, networkFailure } from '../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { fakeCatalog } from '../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeOrdersApi } from '../../../testing/order-fakes';
import { Address } from '../../core/address/address.models';
import { AuthStatus } from '../../core/auth/auth.store';
import { OrderDraft } from '../orders/order-draft';
import { HomePage } from './home-page';

@Component({ template: '' })
class Page {}

const NOT_FOUND = 'Não achamos esse CEP. Confira os números.';

/** O começo do pedido como a pessoa o vê: o formulário do topo e a janela, com o RequestDesk de verdade atrás deles. */
describe('the start of a request on the home page', () => {
  let address: AddressFake;

  beforeEach(() => {
    address = fakeAddressApi();
  });

  afterEach(() => {
    document.body.innerHTML = '';
  });

  const open = async (status: AuthStatus = 'anonymous') => {
    installMatchMedia(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'pedir', component: Page },
          { path: 'lista-de-espera/:ibge', component: Page },
        ]),
        fakeAuthStore(status, status === 'authenticated' ? USER : null).provider,
        fakeCatalog().provider,
        address.provider,
        fakeOrdersApi().provider,
      ],
    });
    const fixture = TestBed.createComponent(HomePage);
    const root = fixture.nativeElement as HTMLElement;
    document.body.appendChild(root);
    await fixture.whenStable();

    const settle = (): Promise<unknown> => fixture.whenStable();
    const form = root.querySelector<HTMLFormElement>('zf-home-web form')!;
    const [category, service] = [...form.querySelectorAll('zf-select')];
    const dialog = (): HTMLElement => root.querySelector('zf-request-window [role="dialog"]')!;
    const alerts = (within: Element): string[] =>
      [...within.querySelectorAll('[role="alert"]')].map(textOf);
    const submit = async (within: Element): Promise<void> => {
      const target = within.matches('form') ? within : within.querySelector('form')!;
      target.dispatchEvent(new Event('submit', { cancelable: true }));
      await settle();
    };
    return {
      root,
      form,
      category,
      service,
      dialog,
      alerts,
      submit,
      settle,
      url: () => TestBed.inject(Router).url,
      trigger: (select: Element) => select.querySelector<HTMLButtonElement>('.trigger')!,
      choose: async (select: Element, name: string): Promise<void> => {
        select.querySelector<HTMLButtonElement>('.trigger')!.click();
        await settle();
        [...select.querySelectorAll<HTMLButtonElement>('[role="option"]')]
          .find((option) => textOf(option).startsWith(name))!
          .click();
        await settle();
      },
      type: async (within: Element, postalCode: string): Promise<void> => {
        const input = within.querySelector<HTMLInputElement>('input[autocomplete="postal-code"]')!;
        input.value = postalCode;
        input.dispatchEvent(new Event('input'));
        await settle();
      },
      card: (name: string, home = 'zf-home-web section:nth-of-type(2)') =>
        [
          ...root.querySelectorAll<HTMLButtonElement>(`${home} button[aria-haspopup="dialog"]`),
        ].find((button) => textOf(button).includes(name))!,
      mark: async (name: string): Promise<void> => {
        [...dialog().querySelectorAll('label.card')]
          .find((label) => textOf(label) === name)!
          .querySelector('input')!
          .click();
        await settle();
      },
      press: async (name: string): Promise<void> => {
        [...dialog().querySelectorAll('button')].find((b) => textOf(b) === name)!.click();
        await settle();
      },
    };
  };
  type Opened = Awaited<ReturnType<typeof open>>;

  /** A janela da Elétrica, com o Chuveiro marcado e um CEP de Chapecó, já em "Ainda não atendemos". */
  const openOutside = async (status: AuthStatus = 'anonymous'): Promise<Opened> => {
    const page = await open(status);
    page.card('Elétrica').click();
    await page.settle();
    await page.mark('Chuveiro');
    await page.type(page.dialog(), '89801-000');
    await page.submit(page.dialog());
    return page;
  };

  describe('in the form of the web', () => {
    it('has the services of the chosen category, and asks for the category first', async () => {
      const { category, service, trigger, choose, settle } = await open();

      expect(textOf(trigger(service))).toBe('Escolha antes a categoria');
      trigger(service).click();
      await settle();
      expect(service.querySelectorAll('[role="option"]')).toHaveLength(0);
      expect(textOf(service.querySelector('.panel')!)).toContain('Escolha antes a categoria.');

      await choose(category, 'Elétrica');
      expect(textOf(trigger(service))).toBe('O que precisa ser feito?');
      trigger(service).click();
      await settle();
      expect([...service.querySelectorAll('[role="option"]')].map(textOf)).toEqual([
        'Tomadas e interruptores',
        'Chuveiro',
        'Luminárias',
        'Quadro de energia',
      ]);
    });

    it('forgets the service when the category changes, and keeps it when the same one is chosen again', async () => {
      const { category, service, trigger, choose } = await open();

      await choose(category, 'Elétrica');
      await choose(service, 'Chuveiro');
      await choose(category, 'Elétrica');
      expect(textOf(trigger(service))).toBe('Chuveiro');

      await choose(category, 'Pintura');
      expect(textOf(trigger(service))).toBe('O que precisa ser feito?');
    });

    it('looks for the address as soon as the postal code is complete, once', async () => {
      const { form, type } = await open();

      await type(form, '89010-10');
      expect(address.find).not.toHaveBeenCalled();

      await type(form, '89010100');
      await type(form, '89010-100');
      expect(address.find).toHaveBeenCalledTimes(1);
      expect(address.find).toHaveBeenCalledWith('89010100');
      expect(form.querySelector<HTMLInputElement>('#home-cep')!.value).toBe('89010-100');
      expect(textOf(form.querySelector('zf-found-address[role="status"]')!)).toBe(
        'Rua XV de Novembro · Centro · Blumenau, SC',
      );
    });

    it('says that it is looking, and forgets the address when a number changes', async () => {
      let answer: (found: Address) => void = () => undefined;
      address.find.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
      const { form, type, settle } = await open();
      const found = form.querySelector('zf-found-address')!;

      await type(form, '89010100');
      expect(textOf(found)).toBe('Procurando o endereço…');

      // A resposta do CEP de antes chega depois de a pessoa mudar o campo: não vale mais.
      await type(form, '8901010');
      answer(BLUMENAU);
      await settle();
      expect(textOf(found)).toBe('');
    });

    it('only complains about what is missing after the person tries to go on', async () => {
      const { form, category, service, trigger, alerts, submit, choose, url } = await open();
      const cep = form.querySelector('#home-cep')!;
      expect(alerts(form)).toEqual([]);

      await submit(form);

      expect(alerts(form)).toEqual([
        'Escolha a categoria e o serviço.',
        'Digite o CEP com 8 números.',
      ]);
      expect(trigger(category).getAttribute('aria-invalid')).toBe('true');
      expect(trigger(category).getAttribute('aria-describedby')).toBe('home-choice-problem');
      expect(trigger(service).getAttribute('aria-invalid')).toBeNull();
      expect(cep.getAttribute('aria-invalid')).toBe('true');
      expect(cep.getAttribute('aria-describedby')).toBe('home-cep-problem');

      await choose(category, 'Elétrica');
      expect(alerts(form)[0]).toBe('Escolha o serviço.');
      expect(trigger(category).getAttribute('aria-invalid')).toBeNull();
      expect(trigger(service).getAttribute('aria-invalid')).toBe('true');
      expect(url()).toBe('/');
    });

    it('says at once that the postal code does not exist, and does not ask again for the same one', async () => {
      address.find.mockRejectedValue(apiFailure(404, 'marketplace.postal_code.not_found'));
      const { form, category, service, alerts, submit, choose, type, url } = await open();
      await choose(category, 'Elétrica');
      await choose(service, 'Chuveiro');

      await type(form, '99999999');
      expect(alerts(form)).toEqual([NOT_FOUND]);

      await submit(form);
      expect(alerts(form)).toEqual([NOT_FOUND]);
      expect(address.find).toHaveBeenCalledTimes(1);
      expect(url()).toBe('/');
    });

    it.each([
      [
        'the services did not answer',
        apiFailure(503, 'marketplace.postal_code.unavailable'),
        'Não deu para conferir o CEP agora. Tente de novo em instantes.',
      ],
      [
        'there is no connection',
        networkFailure(),
        'Não deu para conferir o CEP agora. Tente de novo em instantes.',
      ],
      [
        'there were too many searches',
        apiFailure(429, 'http.rate_limited'),
        'Foram muitas buscas seguidas. Espere um pouco e tente de novo.',
      ],
    ])('when %s, says so and looks again when the person goes on', async (_, failure, text) => {
      address.find.mockRejectedValueOnce(failure);
      const { form, category, service, alerts, submit, choose, type, url } = await open();
      await choose(category, 'Elétrica');
      await choose(service, 'Chuveiro');

      await type(form, '89010100');
      expect(alerts(form)).toEqual([text]);

      await submit(form);
      expect(address.find).toHaveBeenCalledTimes(2);
      expect(url()).toBe('/pedir');
    });

    it('goes on to the order with everything chosen in a city we serve', async () => {
      const { form, category, service, submit, choose, type, dialog, url } = await open();
      await choose(category, 'Elétrica');
      await choose(service, 'Chuveiro');
      await type(form, '89010100');

      await submit(form);

      expect(url()).toBe('/pedir');
      expect(dialog()).toBeNull();
      const draft = TestBed.inject(OrderDraft);
      expect([draft.category()?.name, draft.service()?.name]).toEqual(['Elétrica', 'Chuveiro']);
      expect(draft.search.address()).toEqual(BLUMENAU);
      expect(draft.search.postalCode()).toBe('89010-100');
    });

    it('waits for the search that is still going on, and goes on once', async () => {
      let answer: (found: Address) => void = () => undefined;
      address.find.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
      const { form, category, service, submit, choose, type, settle, url } = await open();
      await choose(category, 'Elétrica');
      await choose(service, 'Chuveiro');
      await type(form, '89010100');

      await submit(form);
      await submit(form);
      expect(url()).toBe('/');
      expect(form.querySelector('button[type="submit"]')?.getAttribute('aria-busy')).toBe('true');

      answer(BLUMENAU);
      // A navegação só começa depois da resposta, então espera uma volta do relógio antes da tela parar.
      await new Promise((resolve) => setTimeout(resolve));
      await settle();
      expect(url()).toBe('/pedir');
      expect(address.find).toHaveBeenCalledTimes(1);
    });

    it('opens the window of the waiting list in a city we do not serve yet', async () => {
      const { form, category, service, submit, choose, type, dialog } = await open();
      await choose(category, 'Elétrica');
      await choose(service, 'Chuveiro');
      await type(form, '89801000');

      await submit(form);

      expect(textOf(dialog().querySelector('h2')!)).toBe('Ainda não atendemos Chapecó');
    });
  });

  describe('in the window of a category', () => {
    it.each(['zf-home-web section:nth-of-type(2)', 'zf-home-mobile .grid'])(
      'opens from a card of %s, with the services of the category to choose one',
      async (home) => {
        const { card, dialog, settle } = await open();

        card('Elétrica', home).click();
        await settle();

        expect(textOf(dialog().querySelector('h2')!)).toBe('Elétrica');
        expect(dialog().getAttribute('aria-labelledby')).toBe(dialog().querySelector('h2')!.id);
        expect(dialog().contains(document.activeElement)).toBe(true);
        const group = dialog().querySelector('[role="radiogroup"]')!;
        expect(textOf(document.getElementById(group.getAttribute('aria-labelledby')!)!)).toBe(
          'O que precisa ser feito?',
        );
        expect([...group.querySelectorAll('label')].map(textOf)).toEqual([
          'Tomadas e interruptores',
          'Chuveiro',
          'Luminárias',
          'Quadro de energia',
        ]);
        expect(group.querySelectorAll('input[type="radio"]')).toHaveLength(4);
      },
    );

    it('writes on the same choice as the form of the web, and does not repeat its warnings behind the window', async () => {
      const {
        root,
        form,
        category,
        service,
        trigger,
        card,
        dialog,
        alerts,
        mark,
        submit,
        press,
        settle,
      } = await open();

      card('Elétrica').click();
      await settle();
      await submit(dialog());
      expect(alerts(root)).toEqual(['Escolha o serviço.', 'Digite o CEP com 8 números.']);
      expect(alerts(form)).toEqual([]);
      expect(form.querySelector('zf-found-address')?.getAttribute('role')).toBeNull();

      await mark('Chuveiro');
      await press('Cancelar');
      expect(dialog()).toBeNull();
      expect(alerts(root)).toEqual([]);
      expect(textOf(trigger(category))).toBe('Elétrica');
      expect(textOf(trigger(service))).toBe('Chuveiro');
    });

    it('goes on to the order with a service and a city we serve', async () => {
      const { card, dialog, mark, type, submit, settle, url } = await open();

      card('Pintura').click();
      await settle();
      await mark('Paredes e tetos');
      await type(dialog(), '89010100');
      expect(textOf(dialog().querySelector('zf-found-address')!)).toContain('Rua XV de Novembro');
      await submit(dialog());

      expect(url()).toBe('/pedir');
    });

    it('gives the focus back to the card when it closes', async () => {
      const { card, press, settle } = await open();
      card('Elétrica').focus();
      card('Elétrica').click();
      await settle();

      await press('Cancelar');

      expect(document.activeElement).toBe(card('Elétrica'));
    });
  });

  describe('in a city we do not serve yet', () => {
    it('invites to the waiting list, and "Trocar o CEP" goes back with the same service and no postal code', async () => {
      const { dialog, press } = await openOutside();

      expect(textOf(dialog())).toContain('Fora da área');
      expect(textOf(dialog())).toContain('Ainda não atendemos Chapecó');

      await press('Trocar o CEP');
      expect(textOf(dialog().querySelector('label.selected')!)).toBe('Chuveiro');
      expect(
        dialog().querySelector<HTMLInputElement>('input[autocomplete="postal-code"]')!.value,
      ).toBe('');
      expect(dialog().querySelector('[role="alert"]')).toBeNull();
    });

    it('sends someone who has not signed in to the page of the list, which asks them to sign in', async () => {
      const { press, url } = await openOutside();

      await press('Entrar na lista de espera');

      expect(url()).toBe('/lista-de-espera/4204202');
      expect(address.joinWaitingList).not.toHaveBeenCalled();
    });

    it('puts someone who signed in on the list right there', async () => {
      const { dialog, press } = await openOutside('authenticated');

      await press('Entrar na lista de espera');

      expect(address.joinWaitingList).toHaveBeenCalledWith(4204202);
      expect(textOf(dialog())).toContain('Você está na lista de espera');
      expect(textOf(dialog())).toContain(USER.maskedPhone);

      await press('Voltar ao início');
      expect(dialog()).toBeNull();
    });

    it('says so when it could not put the person on the list, and lets them try again', async () => {
      address.joinWaitingList.mockRejectedValueOnce(networkFailure());
      const { dialog, alerts, press } = await openOutside('authenticated');

      await press('Entrar na lista de espera');
      expect(alerts(dialog())).toEqual([
        'Não deu para entrar na lista agora. Confira a conexão e tente de novo.',
      ]);

      await press('Entrar na lista de espera');
      expect(textOf(dialog())).toContain('Você está na lista de espera');
    });

    it('goes back to the choice when the city was turned on meanwhile, and then goes on', async () => {
      address.joinWaitingList.mockRejectedValueOnce(
        apiFailure(409, 'marketplace.waiting_list.city_open'),
      );
      const { dialog, press, submit, url } = await openOutside('authenticated');

      await press('Entrar na lista de espera');
      expect(textOf(dialog().querySelector('h2')!)).toBe('Elétrica');

      await submit(dialog());
      expect(url()).toBe('/pedir');
    });
  });
});
