import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { USER, apiFailure, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeObjectUrls } from '../../../testing/object-urls';
import { ORDER, OrdersFake, fakeOrdersApi, summaryOf } from '../../../testing/order-fakes';
import { MyOrderPage } from './my-order-page';
import { MyOrdersPage } from './my-orders-page';

@Component({ template: '' })
class Elsewhere {}

/** "Meus pedidos": a lista e um pedido aberto, com as mesmas rotas do app. */
describe('my orders', () => {
  let orders: OrdersFake;
  let auth: AuthStoreFake;
  let urls: Set<string>;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    orders = fakeOrdersApi();
    urls = fakeObjectUrls().open;
  });

  afterEach(() => {
    document.body.innerHTML = '';
  });

  const settle = async (): Promise<void> => {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  };

  const open = async (path: string, user: typeof USER | null = USER): Promise<void> => {
    installMatchMedia(false, true);
    auth = fakeAuthStore('authenticated', user);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'meus-pedidos', component: MyOrdersPage },
          { path: 'meus-pedidos/:id', component: MyOrderPage },
          { path: '**', component: Elsewhere },
        ]),
        auth.provider,
        orders.provider,
      ],
    });
    harness = await RouterTestingHarness.create();
    document.body.appendChild(harness.fixture.nativeElement as HTMLElement);
    await harness.navigateByUrl(path);
    await settle();
  };

  const main = (): HTMLElement => document.querySelector('main')!;
  const url = (): string => TestBed.inject(Router).url;
  const dialog = (): HTMLElement | null => document.querySelector('[role="dialog"]');
  const press = async (name: string, within: ParentNode = document): Promise<void> => {
    [...within.querySelectorAll('button')].find((item) => textOf(item) === name)!.click();
    await settle();
  };

  describe('the list', () => {
    it('separates the open ones from the closed ones, and each opens its order', async () => {
      orders.list.mockResolvedValue([
        summaryOf(),
        summaryOf({
          id: 'o-2',
          status: 'cancelled',
          schedule: { timing: 'soon', date: null, period: null },
        }),
      ]);

      await open('/meus-pedidos');

      expect([...main().querySelectorAll('h2')].map(textOf)).toEqual(['Abertos', 'Encerrados']);
      const [first, second] = main().querySelectorAll('section a');
      expect(first.getAttribute('href')).toBe('/meus-pedidos/o-1');
      expect(textOf(first)).toBe(
        'Aguardando propostasElétrica · ChuveiroCentro, Blumenau, SCTer, 5 de janeiro · qualquer horário',
      );
      expect(textOf(second)).toContain('Cancelado');
      expect(textOf(second)).toContain('O quanto antes');
      expect(document.querySelector('zf-tab-bar [aria-current="page"]')?.textContent).toContain(
        'Pedidos',
      );
      expect(textOf(main())).not.toContain('Pedido cancelado.');
    });

    it('invites who has no order yet to make the first one', async () => {
      orders.list.mockResolvedValue([]);

      await open('/meus-pedidos', null);

      expect(textOf(main().querySelector('h2')!)).toBe('Você ainda não fez nenhum pedido');
      expect(main().querySelector('section a')?.getAttribute('href')).toBe('/pedir');
      expect(auth.loadUser).toHaveBeenCalled();
    });

    it('says when it could not load, and tries again', async () => {
      orders.list.mockRejectedValueOnce(networkFailure());
      await open('/meus-pedidos');
      expect(textOf(main().querySelector('[role="alert"]')!)).toBe(
        'Não deu para carregar os seus pedidos agora.',
      );

      await press('Tentar de novo');

      expect(main().querySelectorAll('section a')).toHaveLength(1);
    });
  });

  describe('one order', () => {
    it('shows everything the person answered, in the order of the form, and the photos', async () => {
      await open('/meus-pedidos/o-1', null);

      expect(orders.get).toHaveBeenCalledWith('o-1');
      expect(textOf(main().querySelector('h1')!)).toBe('Elétrica · Chuveiro');
      expect(textOf(main())).toContain('Enviado em 28 de dezembro, às 16h20');
      expect(textOf(main())).toContain('Nenhuma proposta ainda');
      const rows = [...main().querySelectorAll('dl > div')].map((row) => [
        textOf(row.querySelector('dt')!),
        textOf(row.querySelector('dd')!),
      ]);
      expect(rows).toEqual([
        ['O que você precisa?', 'Trocar'],
        ['Quais cômodos?', 'Sala, Quarto'],
        ['Onde', 'Rua XV de Novembro, 120, Apto 302 Centro, Blumenau, SC · 89010-100'],
        ['Como é o imóvel?', 'Apartamento'],
        ['Descrição', 'O chuveiro parou de esquentar.'],
        ['Quando', 'Ter, 5 de janeiro · qualquer horário'],
        ['Fotos', ''],
      ]);
      expect([...main().querySelectorAll('dd img')].map((img) => img.getAttribute('alt'))).toEqual([
        'Foto 1 do pedido',
        'Foto 2 do pedido',
      ]);
      expect(orders.photo.mock.calls).toEqual([
        ['o-1', 1],
        ['o-1', 2],
      ]);

      await harness.navigateByUrl('/');
      expect(urls.size).toBe(0);
    });

    it('is cancelled only after the person confirms, and the list says so', async () => {
      await open('/meus-pedidos/o-1');

      await press('Cancelar pedido', main());
      expect(textOf(dialog()!.querySelector('h2')!)).toBe('Cancelar este pedido?');
      await press('Manter pedido');
      expect(dialog()).toBeNull();
      expect(orders.cancel).not.toHaveBeenCalled();

      await press('Cancelar pedido', main());
      await press('Cancelar pedido', dialog()!);

      expect(orders.cancel).toHaveBeenCalledWith('o-1');
      expect(url()).toBe('/meus-pedidos');
      expect(textOf(main().querySelector('[role="status"]')!)).toBe('Pedido cancelado.');
    });

    it('stays open when it could not be cancelled', async () => {
      orders.cancel.mockRejectedValueOnce(networkFailure());
      await open('/meus-pedidos/o-1');
      await press('Cancelar pedido', main());

      await press('Cancelar pedido', dialog()!);

      expect(textOf(dialog()!.querySelector('[role="alert"]')!)).toContain(
        'Não conseguimos cancelar agora.',
      );
      expect(url()).toBe('/meus-pedidos/o-1');
    });

    it('cannot be cancelled again, and has no photos nor proposals to wait for', async () => {
      orders.get.mockResolvedValue({
        ...ORDER,
        status: 'cancelled',
        photos: 0,
        cancelledAt: '2026-12-28T20:00:00Z',
      });

      await open('/meus-pedidos/o-1');

      expect(textOf(main())).toContain('Cancelado em 28 de dezembro, às 17h00');
      expect(textOf(main())).not.toContain('Nenhuma proposta ainda');
      expect(main().querySelector('button')).toBeNull();
      expect(textOf(main().querySelector('dl')!)).not.toContain('Fotos');
    });

    it('goes back to the list when it does not exist or is of someone else', async () => {
      orders.get.mockRejectedValue(apiFailure(404, 'marketplace.order.not_found'));

      await open('/meus-pedidos/o-9');

      expect(url()).toBe('/meus-pedidos');
    });

    it('says when it could not load, and tries again; a photo that does not come leaves its place', async () => {
      orders.get.mockRejectedValueOnce(networkFailure());
      orders.photo.mockRejectedValueOnce(networkFailure());
      await open('/meus-pedidos/o-1');
      expect(textOf(main().querySelector('[role="alert"]')!)).toBe(
        'Não deu para carregar o pedido agora.',
      );

      await press('Tentar de novo');

      expect(textOf(main().querySelector('h1')!)).toBe('Elétrica · Chuveiro');
      expect(main().querySelectorAll('dd img')).toHaveLength(1);
      expect(main().querySelectorAll('dd zf-icon')).toHaveLength(1);
    });
  });
});
