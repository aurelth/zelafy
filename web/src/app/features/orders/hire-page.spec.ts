import { jest } from '@jest/globals';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeObjectUrls } from '../../../testing/object-urls';
import {
  CHECKOUT,
  HIRE,
  HiresFake,
  ORDER,
  OrdersFake,
  WAITING_HIRE,
  fakeHiresApi,
  fakeOffersApi,
  fakeOrdersApi,
} from '../../../testing/order-fakes';
import { Hire } from './hire.models';
import { HirePage, PIX_CHECK_MS } from './hire-page';
import { MyOrderPage } from './my-order-page';

@Component({ template: 'outra tela' })
class Elsewhere {}

const PATH = '/meus-pedidos/o-1/contratar/p-1';
const BACK = '/meus-pedidos/o-1';

/** Contratar: conferir, pagar no Pix ou no cartão e voltar ao pedido. */
describe('hiring', () => {
  let hires: HiresFake;
  let orders: OrdersFake;
  let harness: RouterTestingHarness;
  const writeText = jest.fn<(text: string) => Promise<void>>();

  beforeEach(() => {
    hires = fakeHiresApi();
    orders = fakeOrdersApi();
    fakeObjectUrls();
    window.scrollTo = jest.fn();
    writeText.mockReset().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
  });

  afterEach(() => {
    jest.useRealTimers();
    document.body.innerHTML = '';
  });

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 3; i++) {
      await new Promise((resolve) => setTimeout(resolve));
      await harness.fixture.whenStable();
    }
  };
  const open = async (): Promise<void> => {
    installMatchMedia(false, true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'meus-pedidos/:id', component: MyOrderPage },
          { path: 'meus-pedidos/:id/contratar/:proposta', component: HirePage },
          { path: '**', component: Elsewhere },
        ]),
        fakeAuthStore('authenticated').provider,
        hires.provider,
        orders.provider,
        fakeOffersApi().provider,
      ],
    });
    harness = await RouterTestingHarness.create();
    document.body.appendChild(harness.fixture.nativeElement as HTMLElement);
    await harness.navigateByUrl(PATH);
    await settle();
  };

  const main = (): HTMLElement => document.querySelector('main')!;
  const url = (): string => TestBed.inject(Router).url;
  const title = (): string => textOf(main().querySelector('h1')!);
  const alerts = (): string[] => [...document.querySelectorAll('[role="alert"]')].map(textOf);
  const formShown = (): boolean =>
    document.querySelector<HTMLElement>('zf-payment-form')!.closest('[hidden]') === null;
  const press = async (name: string): Promise<void> => {
    [...document.querySelectorAll('button')].find((item) => textOf(item).includes(name))!.click();
    await settle();
  };
  const write = async (label: string, text: string): Promise<HTMLInputElement> => {
    const found = [...document.querySelectorAll('label')].find((item) => textOf(item) === label)!;
    const field = document.getElementById(found.htmlFor) as HTMLInputElement;
    field.value = text;
    field.dispatchEvent(new Event('input'));
    await settle();
    return field;
  };
  const payer = async (): Promise<void> => {
    await write('CPF de quem paga', '52998224725');
    await write('E-mail para o comprovante', ' marina@exemplo.com ');
  };
  const card = async (number = '4000000000000002'): Promise<void> => {
    await press('Cartão de crédito');
    await write('Número do cartão', number);
    await write('Validade', '1299');
    await write('Código de segurança', '123');
    await write('Nome como está no cartão', 'marina souza');
  };
  const send = async (): Promise<void> => {
    document.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  };

  describe('before paying', () => {
    it('shows who comes, for what, where, for how much, and what protects the payment', async () => {
      await open();

      expect(hires.checkout).toHaveBeenCalledWith('o-1', 'p-1');
      expect(title()).toBe('Contratar Rafael P.');
      const page = textOf(main());
      expect(page).toContain('Serviço Elétrica · Chuveiro');
      expect(page).toContain(
        'Onde Rua XV de Novembro, 120, Apto 302 Centro, Blumenau, SC · 89010-100',
      );
      expect(page).toContain('Com material. Sem taxa a mais para você.');
      expect(page).toContain('Cancelamento grátis até seg, 4 de janeiro, às 8h.');
      expect(page).toContain('Pagamento de teste: nada é cobrado.');
      expect(textOf(main().querySelector('button[type="submit"]')!)).toBe(
        'Pagar R$ 210,00 com Pix',
      );
      expect(main().querySelector('a')!.getAttribute('href')).toBe(BACK);
    });

    it('does not promise what it cannot, and only shows the test box in a test', async () => {
      hires.checkout.mockResolvedValue({
        ...CHECKOUT,
        offer: { ...CHECKOUT.offer, includesMaterial: false },
        freeCancellationUntil: null,
        simulated: false,
      });

      await open();

      const page = textOf(main());
      expect(page).toContain('Só mão de obra. Sem taxa a mais para você.');
      expect(page).toContain('depois de pagar, o cancelamento é só com o suporte.');
      expect(page).not.toContain('Pagamento de teste');
    });

    it('says when there is no way to pay now', async () => {
      hires.checkout.mockResolvedValue({ ...CHECKOUT, available: false });

      await open();

      expect(textOf(main())).toContain('O pagamento não está disponível agora');
      expect(document.querySelector('form')).toBeNull();
    });

    it('goes back to the order when the proposal is gone', async () => {
      hires.checkout.mockRejectedValue(apiFailure(404, 'marketplace.proposal.not_found'));

      await open();

      expect(url()).toBe(BACK);
    });

    it('says when it could not load, and tries again', async () => {
      hires.checkout.mockRejectedValueOnce(networkFailure());
      await open();
      expect(alerts()).toEqual(['Não deu para carregar a proposta agora.']);

      await press('Tentar de novo');

      expect(title()).toBe('Contratar Rafael P.');
    });

    it('says what is missing only after trying, for each way to pay', async () => {
      await open();
      expect(alerts()).toEqual([]);
      await send();
      expect(alerts()).toEqual([
        'Confira o CPF.',
        'Digite um e-mail válido.',
        'Faltam 2 itens. Veja o que está em vermelho.',
      ]);

      await press('Cartão de crédito');
      expect(alerts()).toEqual([]);
      await payer();
      await send();
      expect(alerts()).toEqual([
        'Confira o número do cartão.',
        'Confira a validade.',
        '3 ou 4 números.',
        'Digite o nome.',
        'Faltam 4 itens. Veja o que está em vermelho.',
      ]);
      expect(hires.pay).not.toHaveBeenCalled();
    });
  });

  describe('with a card', () => {
    it('pays once, never sends the number, and goes back to the order with the news', async () => {
      const answer = deferred<Hire>();
      hires.pay.mockReturnValue(answer.promise);
      await open();
      await payer();
      await card();
      orders.get.mockResolvedValue({ ...ORDER, status: 'hired', hire: HIRE });

      await send();
      await send();
      answer.resolve(HIRE);
      await settle();

      expect(hires.pay).toHaveBeenCalledTimes(1);
      const [order, sent] = hires.pay.mock.calls[0];
      expect(order).toBe('o-1');
      expect(sent).toEqual({
        id: expect.any(String),
        proposalId: 'p-1',
        method: 'card',
        cpf: '529.982.247-25',
        email: 'marina@exemplo.com',
        cardToken: 'simulated-approved',
      });
      expect(url()).toBe(BACK);
      expect(textOf(main().querySelector('zf-told')!)).toBe(
        'Pagamento aprovado. Rafael foi avisado e vai no dia 5 de janeiro.',
      );
    });

    it('refused by the bank says that nothing was charged, and the next try is another one', async () => {
      hires.pay.mockResolvedValue({ ...HIRE, status: 'declined' });
      await open();
      await payer();
      await card('4000 0000 0000 0000');

      await send();

      expect(hires.pay.mock.calls[0][1].cardToken).toBe('simulated-declined');
      expect(textOf(main())).toContain('O banco não aprovou o pagamento. Nada foi cobrado.');
      await send();
      const [[, first], [, second]] = hires.pay.mock.calls;
      expect(second.id).not.toBe(first.id);

      await press('Pix');
      expect(textOf(main())).not.toContain('O banco não aprovou');
    });

    it('without an answer, tries again as the same payment; with other data, as another', async () => {
      hires.pay.mockRejectedValue(networkFailure());
      await open();
      await payer();
      await card();

      await send();
      expect(alerts()).toEqual([
        'Não conseguimos falar com o pagamento agora. Confira sua conexão e tente de novo: você não paga duas vezes.',
      ]);
      await send();
      await press('Pix');
      expect(alerts()).toEqual([]);
      await send();

      const [first, second, third] = hires.pay.mock.calls.map(([, sent]) => sent);
      expect(second.id).toBe(first.id);
      expect(third.id).not.toBe(first.id);
      expect(third.cardToken).toBeNull();
    });

    it.each([
      [503, 'marketplace.hire.unavailable', 'O pagamento não está disponível agora.'],
      [400, 'marketplace.hire.cpf_invalid', 'Confira o CPF de quem paga.'],
      [429, 'http.rate_limited', 'Foram muitas tentativas seguidas.'],
    ])('says why it was refused (%i)', async (status, code, text) => {
      hires.pay.mockRejectedValue(apiFailure(status, code));
      await open();
      await payer();

      await send();

      expect(alerts()[0]).toContain(text);
    });

    it.each([
      [404, 'marketplace.proposal.not_found'],
      [409, 'marketplace.order.hired'],
    ])('goes back to the order when it changed meanwhile (%i)', async (status, code) => {
      hires.pay.mockRejectedValue(apiFailure(status, code));
      await open();
      await payer();

      await send();

      expect(url()).toBe(BACK);
    });
  });

  describe('with a Pix', () => {
    const waiting = async (): Promise<void> => {
      hires.pay.mockResolvedValue(WAITING_HIRE);
      await open();
      await payer();
      orders.get.mockResolvedValue({ ...ORDER, status: 'paying', hire: WAITING_HIRE });
      await send();
    };
    const tick = async (): Promise<void> => {
      jest.advanceTimersByTime(PIX_CHECK_MS);
      await settle();
    };

    it('shows the code, copies it, and keeps what was typed for who changes their mind', async () => {
      await waiting();

      expect(title()).toBe('Pague com Pix');
      expect(formShown()).toBe(false);
      expect(textOf(main())).toContain('Este código vale por 30 minutos, até 21h13.');
      expect(textOf(main())).toContain('PIX-DE-TESTE');
      const qr = main().querySelector('svg[aria-label="QR Code do Pix"] path')!;
      expect(qr.getAttribute('d')).toMatch(/^M2 2h1v1h-1z/);

      await press('Copiar o código Pix');
      expect(writeText).toHaveBeenCalledWith('PIX-DE-TESTE');
      expect(textOf(main())).toContain('Código copiado');

      await press('Trocar a forma de pagamento');
      expect(formShown()).toBe(true);
      expect(main().querySelector('zf-pix-panel')).toBeNull();
      expect((await write('CPF de quem paga', '52998224725')).value).toBe('529.982.247-25');
    });

    it('says when the browser does not let it copy', async () => {
      writeText.mockRejectedValue(new Error('negado'));
      await waiting();

      await press('Copiar o código Pix');

      expect(alerts()).toEqual(['O navegador não deixou copiar. Toque no código acima e copie.']);
    });

    it('that was already waiting opens straight away', async () => {
      orders.get.mockResolvedValue({ ...ORDER, status: 'paying', hire: WAITING_HIRE });

      await open();

      expect(title()).toBe('Pague com Pix');
    });

    it('for another proposal does not get in the way of this one', async () => {
      orders.get.mockResolvedValue({
        ...ORDER,
        status: 'paying',
        hire: { ...WAITING_HIRE, proposalId: 'p-9' },
      });

      await open();

      expect(formShown()).toBe(true);
    });

    it('goes on by itself when the payment arrives', async () => {
      jest.useFakeTimers({
        doNotFake: ['setTimeout', 'queueMicrotask', 'nextTick'],
      });
      await waiting();
      const asked = orders.get.mock.calls.length;
      orders.get.mockRejectedValueOnce(networkFailure());
      await tick();
      await tick();
      expect(orders.get).toHaveBeenCalledTimes(asked + 2);
      expect(title()).toBe('Pague com Pix');

      orders.get.mockResolvedValue({ ...ORDER, status: 'hired', hire: HIRE });
      await tick();

      expect(url()).toBe(BACK);
      expect(textOf(main())).toContain('Pagamento aprovado.');
    });

    it('is asked about as soon as the person comes back from the app of the bank, and not before', async () => {
      jest.useFakeTimers({
        doNotFake: ['setTimeout', 'queueMicrotask', 'nextTick'],
      });
      await waiting();
      const asked = orders.get.mock.calls.length;
      const visible = jest.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
      await tick();
      expect(orders.get).toHaveBeenCalledTimes(asked);

      visible.mockReturnValue('visible');
      document.dispatchEvent(new Event('visibilitychange'));
      await settle();
      expect(orders.get).toHaveBeenCalledTimes(asked + 1);
      visible.mockRestore();

      await press('Trocar a forma de pagamento');
      await tick();
      expect(orders.get).toHaveBeenCalledTimes(asked + 1);
    });

    it('ends when nobody pays, and another code is one touch away', async () => {
      jest.useFakeTimers({
        doNotFake: ['setTimeout', 'queueMicrotask', 'nextTick'],
      });
      await waiting();
      orders.get.mockResolvedValue(ORDER);
      await tick();

      expect(textOf(main())).toContain('O código do Pix venceu');
      hires.pay.mockRejectedValueOnce(networkFailure());
      await press('Gerar outro código');
      expect(alerts()).toHaveLength(2);
      await press('Gerar outro código');

      expect(title()).toBe('Pague com Pix');
      const ids = hires.pay.mock.calls.map(([, sent]) => sent.id);
      expect(ids[1]).not.toBe(ids[0]);
      expect(ids[2]).toBe(ids[1]);
      await tick();
      await press('Trocar a forma de pagamento');
      expect(formShown()).toBe(true);
    });

    it('of an order cancelled somewhere else goes back to it', async () => {
      jest.useFakeTimers({
        doNotFake: ['setTimeout', 'queueMicrotask', 'nextTick'],
      });
      await waiting();
      orders.get.mockResolvedValue({ ...ORDER, status: 'cancelled' });

      await tick();

      expect(url()).toBe(BACK);
      expect(textOf(main())).not.toContain('Pagamento aprovado.');
    });

    it('in a test, is paid or runs out when the person says so', async () => {
      await waiting();
      hires.simulate.mockResolvedValueOnce({ ...WAITING_HIRE, status: 'expired', pixCode: null });
      await press('Prazo acabou');
      expect(hires.simulate).toHaveBeenLastCalledWith('o-1', false);
      expect(textOf(main())).toContain('O código do Pix venceu');

      await press('Gerar outro código');
      orders.get.mockResolvedValue({ ...ORDER, status: 'hired', hire: HIRE });
      await press('Pix pago');

      expect(hires.simulate).toHaveBeenLastCalledWith('o-1', true);
      expect(url()).toBe(BACK);
    });

    it('in a test that was already settled, asks how it is', async () => {
      await waiting();
      hires.simulate.mockRejectedValue(apiFailure(404, 'marketplace.hire.not_found'));
      orders.get.mockResolvedValue({ ...ORDER, status: 'hired', hire: HIRE });

      await press('Pix pago');

      expect(url()).toBe(BACK);
    });

    it('that is not a test has no box to choose the answer', async () => {
      hires.pay.mockResolvedValue({ ...WAITING_HIRE, simulated: false });
      await open();
      await payer();
      await send();

      expect(main().querySelector('zf-pix-panel')).not.toBeNull();
      expect(textOf(main().querySelector('zf-pix-panel')!)).not.toContain('Pagamento de teste');
    });
  });
});
