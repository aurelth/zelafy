import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { USER, apiFailure, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeObjectUrls } from '../../../testing/object-urls';
import {
  OFFER,
  ORDER,
  HIRE,
  HiresFake,
  OffersFake,
  OrdersFake,
  WAITING_HIRE,
  fakeHiresApi,
  fakeOffersApi,
  fakeOrdersApi,
  summaryOf,
} from '../../../testing/order-fakes';
import { CatalogFake, fakeCatalog } from '../../../testing/catalog-fakes';
import { Hire } from './hire.models';
import { OfferPage } from './offer-page';
import { MyOrderPage } from './my-order-page';
import { MyOrdersPage } from './my-orders-page';
import { Order } from './order.models';

@Component({ template: '' })
class Elsewhere {}

/** "Meus pedidos": a lista e um pedido aberto, com as mesmas rotas do app. */
describe('my orders', () => {
  let orders: OrdersFake;
  let offers: OffersFake;
  let hires: HiresFake;
  let catalog: CatalogFake;
  let auth: AuthStoreFake;
  let urls: Set<string>;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    orders = fakeOrdersApi();
    offers = fakeOffersApi();
    hires = fakeHiresApi();
    catalog = fakeCatalog();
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
          { path: 'meus-pedidos/:id/propostas/:proposta', component: OfferPage },
          { path: '**', component: Elsewhere },
        ]),
        auth.provider,
        orders.provider,
        offers.provider,
        hires.provider,
        catalog.provider,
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
    it('separates the open, the hired and the closed ones, and each opens its order', async () => {
      orders.list.mockResolvedValue([
        summaryOf(),
        summaryOf({
          id: 'o-2',
          status: 'cancelled',
          schedule: { timing: 'soon', date: null, period: null },
        }),
        summaryOf({ id: 'o-3', status: 'paying', proposals: 2 }),
        summaryOf({
          id: 'o-4',
          status: 'hired',
          hired: { professional: 'Rafael P.', date: '2027-01-04', period: 'morning' },
        }),
      ]);

      await open('/meus-pedidos');

      expect([...main().querySelectorAll('h2')].map(textOf)).toEqual([
        'Abertos',
        'Contratados',
        'Encerrados',
      ]);
      const [first, paying, hired, second] = main().querySelectorAll('section a');
      expect(first.getAttribute('href')).toBe('/meus-pedidos/o-1');
      expect(textOf(first)).toBe(
        'Aguardando propostasElétrica · ChuveiroCentro, Blumenau, SCTer, 5 de janeiro · qualquer horário',
      );
      expect(textOf(paying)).toContain('Falta pagar');
      expect(textOf(hired)).toContain('Contratado');
      expect(textOf(hired)).toContain('Rafael P. · Seg, 4 de janeiro · manhã');
      expect(textOf(second)).toContain('Cancelado');
      expect(textOf(second)).toContain('O quanto antes');
      expect(document.querySelector('zf-tab-bar [aria-current="page"]')?.textContent).toContain(
        'Pedidos',
      );
      expect(textOf(main())).not.toContain('Pedido cancelado.');
      expect(textOf(main().querySelector('a[href="/pedir"]')!)).toBe('Pedir orçamentos');
    });

    it('says how many proposals there are to compare, in blue, and waits for them in yellow', async () => {
      orders.list.mockResolvedValue([
        summaryOf({ proposals: 3 }),
        summaryOf({ id: 'o-2', proposals: 1 }),
        summaryOf({ id: 'o-3', proposals: 0 }),
        summaryOf({ id: 'o-4', status: 'cancelled', proposals: 2 }),
      ]);

      await open('/meus-pedidos');

      const chips = [...main().querySelectorAll('zf-chip')];
      expect(chips.map(textOf)).toEqual([
        '3 propostas',
        '1 proposta',
        'Aguardando propostas',
        'Cancelado',
      ]);
      const colors = ['bg-info', 'bg-info', 'bg-waiting', 'bg-danger-soft'];
      expect(chips.map((chip, i) => chip.classList.contains(colors[i]))).not.toContain(false);
      expect(chips.map((chip) => chip.querySelector('zf-icon'))).not.toContain(null);
    });

    it('invites who has no order yet to make the first one', async () => {
      orders.list.mockResolvedValue([]);

      await open('/meus-pedidos', null);

      expect(textOf(main().querySelector('h2')!)).toBe('Você ainda não fez nenhum pedido');
      expect(main().querySelector('section a')?.getAttribute('href')).toBe('/pedir');
      expect(main().querySelectorAll('a[href="/pedir"]')).toHaveLength(1);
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
        ['Fotos (toque para ampliar)', ''],
      ]);
      expect(main().querySelectorAll('dd img')).toHaveLength(2);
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

      expect(textOf(main())).toContain('Cancelado em 28 de dezembro, às 17h');
      expect(textOf(main())).not.toContain('Nenhuma proposta ainda');
      expect(offers.list).not.toHaveBeenCalled();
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

  describe('the photos of the order', () => {
    it('open larger, one after the other, and one that did not come can be tried again', async () => {
      orders.photo.mockRejectedValueOnce(networkFailure());
      await open('/meus-pedidos/o-1');

      main().querySelector<HTMLElement>('[aria-label="Ampliar a foto 1"]')!.click();
      await settle();
      expect(textOf(dialog()!.querySelector('h2')!)).toBe('Foto 1 do pedido');
      await press('Não carregou. Tentar de novo', dialog()!);
      expect(orders.photo).toHaveBeenLastCalledWith('o-1', 1);
      expect(dialog()!.querySelector('[data-stage] img')).not.toBeNull();

      dialog()!.querySelector<HTMLElement>('[aria-label="Próxima foto"]')!.click();
      await settle();
      expect(textOf(dialog()!.querySelector('h2')!)).toBe('Foto 2 do pedido');
      dialog()!.querySelector<HTMLElement>('[aria-label="Fechar"]')!.click();
      await settle();
      expect(dialog()).toBeNull();
    });
  });

  describe('the proposals', () => {
    const THIAGO = {
      ...OFFER,
      id: 'p-2',
      professional: 'Thiago A.',
      hasPhoto: true,
      priceCents: 9_000,
      includesMaterial: false,
      date: '2027-01-06',
    };
    const names = (): string[] => [...main().querySelectorAll('zf-offer-list h3')].map(textOf);

    it('are compared by price or by day, each with its terms and its two ways on', async () => {
      offers.list.mockResolvedValue([OFFER, THIAGO]);

      await open('/meus-pedidos/o-1');

      expect(offers.list).toHaveBeenCalledWith('o-1');
      expect(textOf(main().querySelector('zf-order-status-chip')!)).toBe('2 propostas');
      expect(textOf(main().querySelector('zf-offer-list h2')!)).toBe('2 propostas para comparar');
      expect(names()).toEqual(['Thiago A.', 'Rafael P.']);
      const [first, second] = main().querySelectorAll('zf-offer-list li');
      expect(textOf(first)).toContain('R$ 90,00só mão de obra');
      expect(textOf(first)).toContain('Pode fazer qua, 6 de janeiro · manhã');
      expect(textOf(second)).toContain('R$ 210,00com material');
      expect(textOf(second)).toContain('Documento verificado');
      expect(textOf(second)).toContain('Chuveiro novo, troca e teste.');
      expect([...second.querySelectorAll('a')].map((a) => a.getAttribute('href'))).toEqual([
        '/meus-pedidos/o-1/propostas/p-1',
        '/meus-pedidos/o-1/contratar/p-1',
      ]);
      expect(offers.photo.mock.calls).toEqual([['o-1', 'p-2']]);
      expect(first.querySelector('zf-avatar img')).not.toBeNull();

      const [, byDay] = main().querySelectorAll<HTMLInputElement>('zf-offer-list input');
      byDay.click();
      await settle();
      expect(names()).toEqual(['Rafael P.', 'Thiago A.']);

      await harness.navigateByUrl('/');
      expect(urls.size).toBe(0);
    });

    it('have nothing to sort when there is only one, and a photo that does not come leaves the initials', async () => {
      offers.list.mockResolvedValue([THIAGO]);
      offers.photo.mockRejectedValue(networkFailure());

      await open('/meus-pedidos/o-1');

      expect(textOf(main().querySelector('zf-offer-list h2')!)).toBe('1 proposta');
      expect(main().querySelector('zf-offer-list input')).toBeNull();
      expect(textOf(main().querySelector('zf-offer-avatar')!)).toBe('TA');
    });

    it('can be tried again without losing the order', async () => {
      offers.list.mockRejectedValueOnce(networkFailure());
      await open('/meus-pedidos/o-1');
      expect(textOf(main().querySelector('[role="alert"]')!)).toBe(
        'Não deu para carregar as propostas agora.',
      );
      expect(textOf(main())).toContain('O seu pedido');

      await press('Tentar de novo');

      expect(textOf(main())).toContain('Nenhuma proposta ainda');
    });
  });

  describe('a hired order', () => {
    const FUTURE = '2099-01-04T11:00:00Z';
    const hired = (change: Partial<Hire> = {}): Order => ({
      ...ORDER,
      status: 'hired',
      hire: { ...HIRE, cancellableUntil: FUTURE, ...change },
    });
    const undone = (change: Partial<Hire> = {}): Hire => ({
      ...HIRE,
      status: 'cancelled',
      cancelledBy: 'client',
      professional: 'Rafael P.',
      phone: null,
      cancelledAt: '2026-12-28T23:52:00Z',
      ...change,
    });

    it('shows who comes, how to call, what was paid and until when it can be undone', async () => {
      orders.get.mockResolvedValue(hired({ cancellableUntil: '2099-01-04T11:00:00Z' }));

      await open('/meus-pedidos/o-1');

      const page = textOf(main());
      expect(textOf(main().querySelector('zf-order-status-chip')!)).toBe('Contratado');
      expect(page).toContain('Rafael Pereira');
      expect(page).toContain('Telefone (47) 90000-0102');
      expect(page).toContain('Quando Ter, 5 de janeiro · manhã');
      expect(page).toContain('Pix, em 28 de dezembro, às 20h46R$ 210,00');
      expect(page).toContain(
        'Grátis até dom, 4 de janeiro, às 8h. Depois disso, fale com o suporte.',
      );
      expect(page).not.toContain('Pagamento aprovado.');
      expect(page).not.toContain('Cancelar pedido');
      const links = [...main().querySelectorAll('a')].map((a) => a.getAttribute('href'));
      expect(links).toContain('tel:+5547900000102');
      expect(links).toContain('/meus-pedidos/o-1/propostas/p-1');
      expect(offers.list).not.toHaveBeenCalled();
      expect([...main().querySelectorAll('h2')].map(textOf)).toEqual([
        'Rafael Pereira',
        'Pagamento',
        'O seu pedido',
      ]);
    });

    it('says how it was paid with a card, and does without a phone', async () => {
      orders.get.mockResolvedValue(hired({ method: 'card', phone: null }));

      await open('/meus-pedidos/o-1');

      expect(textOf(main())).toContain('Cartão de crédito, em 28 de dezembro, às 20h46');
      expect(textOf(main())).not.toContain('Telefone');
      expect(main().querySelector('a[href^="tel:"]')).toBeNull();
    });

    it('is undone only after the person confirms, and shows that the money goes back', async () => {
      orders.get.mockResolvedValueOnce(hired()).mockResolvedValue({
        ...ORDER,
        status: 'cancelled',
        photos: 0,
        cancelledAt: '2026-12-28T23:52:00Z',
        hire: undone(),
      });
      await open('/meus-pedidos/o-1');

      await press('Cancelar contratação', main());
      expect(textOf(dialog()!)).toContain(
        'Rafael é avisado, o pedido é encerrado e os R$ 210,00 voltam para você.',
      );
      await press('Manter', dialog()!);
      expect(hires.cancel).not.toHaveBeenCalled();
      await press('Cancelar contratação', main());
      await press('Cancelar contratação', dialog()!);

      expect(hires.cancel).toHaveBeenCalledWith('o-1');
      expect(dialog()).toBeNull();
      const page = textOf(main());
      expect(page).toContain('Os R$ 210,00 vão voltar para você');
      expect(page).toContain(
        'Estamos pedindo a devolução agora. O valor volta para a conta que pagou o Pix.',
      );
      expect(page).toContain('Profissional Rafael P. Era para Ter, 5 de janeiro · manhã');
      expect(main().querySelector('a[href="/pedir"]')).not.toBeNull();
      expect(main().querySelector('button')).toBeNull();
    });

    it('stays as it is when it could not be undone', async () => {
      orders.get.mockResolvedValue(hired());
      hires.cancel.mockRejectedValueOnce(networkFailure());
      await open('/meus-pedidos/o-1');
      await press('Cancelar contratação', main());
      await press('Cancelar contratação', dialog()!);

      expect(textOf(dialog()!.querySelector('[role="alert"]')!)).toContain(
        'Não conseguimos cancelar',
      );
      expect(orders.get).toHaveBeenCalledTimes(1);
    });

    it.each(['by the clock here', 'by what the server says'])(
      'within the last day, %s, sends the person to the support',
      async (who) => {
        const here = who === 'by the clock here';
        orders.get.mockResolvedValue(
          hired(here ? { cancellableUntil: '2020-01-01T11:00:00Z' } : {}),
        );
        hires.cancel.mockRejectedValue(apiFailure(409, 'marketplace.hire.too_late'));
        await open('/meus-pedidos/o-1');
        if (!here) {
          await press('Cancelar contratação', main());
          await press('Cancelar contratação', dialog()!);
        }

        expect(dialog()).toBeNull();
        expect(textOf(main())).toContain(
          'Faltam menos de 24 horas para o serviço. Para cancelar, fale com o suporte.',
        );
        expect(textOf(main())).not.toContain('Cancelar contratação');
        expect(main().querySelector('a[href^="mailto:"]')).not.toBeNull();
      },
    );

    it('tells when the refund was asked for, on the card that paid', async () => {
      orders.get.mockResolvedValue({
        ...ORDER,
        status: 'cancelled',
        hire: undone({ method: 'card', refundedAt: '2026-12-28T23:53:00Z' }),
      });

      await open('/meus-pedidos/o-1');

      expect(textOf(main())).toContain(
        'Pedimos a devolução em 28 de dezembro, às 20h53. O valor aparece como crédito na fatura',
      );
    });

    it('comes back with an explanation when the professional gives up, with the proposals to choose', async () => {
      orders.get.mockResolvedValue({ ...ORDER, hire: undone({ cancelledBy: 'professional' }) });
      offers.list.mockResolvedValue([OFFER]);

      await open('/meus-pedidos/o-1');

      const page = textOf(main());
      expect(page).toContain('O profissional não pode fazer o serviço');
      expect(page).toContain(
        'Rafael P. cancelou em 28 de dezembro, às 20h52, e os R$ 210,00 vão voltar para você.',
      );
      expect(textOf(main().querySelector('zf-offer-list h2')!)).toBe('1 proposta');
      expect(page).toContain('Cancelar pedido');
      expect(page).not.toContain('Era para');
    });

    it('cancelled after the professional gave up does not send the person to other proposals', async () => {
      orders.get.mockResolvedValue({
        ...ORDER,
        status: 'cancelled',
        hire: undone({ cancelledBy: 'professional' }),
      });

      await open('/meus-pedidos/o-1');

      expect(textOf(main())).toContain('Os R$ 210,00 vão voltar para você');
      expect(textOf(main())).not.toContain('voltou a receber propostas');
    });

    it('that still has to be paid says so, and leads to the Pix', async () => {
      orders.get.mockResolvedValue({ ...ORDER, status: 'paying', hire: WAITING_HIRE });
      offers.list.mockResolvedValue([OFFER]);

      await open('/meus-pedidos/o-1');

      expect(textOf(main().querySelector('zf-order-status-chip')!)).toBe('Falta pagar');
      expect(textOf(main())).toContain('O Pix para contratar Rafael P. vale até 21h13.');
      expect(textOf(main().querySelector('a[href="/meus-pedidos/o-1/contratar/p-1"]')!)).toBe(
        'Pagar com Pix',
      );
      expect(offers.list).toHaveBeenCalled();
      expect(textOf(main())).toContain('Cancelar pedido');
    });
  });

  describe('the profile of who proposed', () => {
    const PATH = '/meus-pedidos/o-1/propostas/p-1';

    it('shows who it is, what they do and where, and the proposal', async () => {
      await open(PATH, null);

      expect(offers.get).toHaveBeenCalledWith('o-1', 'p-1');
      expect(textOf(main().querySelector('h1')!)).toBe('Rafael P.');
      expect(textOf(main())).toContain('Eletricista há 12 anos.');
      expect([...main().querySelectorAll('zf-tag-list li')].map(textOf)).toEqual([
        'Elétrica: Chuveiro',
        'Blumenau',
        'Itajaí',
      ]);
      expect(textOf(main())).toContain('Ainda não há avaliações.');
      expect(textOf(main())).toContain('Ter, 5 de janeiro · manhã');
      expect(textOf(main())).toContain('R$ 210,00com material');
      expect(main().querySelector('a')?.getAttribute('href')).toBe('/meus-pedidos/o-1');
      expect(auth.loadUser).toHaveBeenCalled();
    });

    it('of who was already hired has nothing to hire', async () => {
      offers.get.mockResolvedValue({
        offer: OFFER,
        about: '',
        services: [],
        cities: [],
        hired: true,
      });

      await open(PATH);

      expect(textOf(main())).toContain('A proposta que você contratou');
      expect(textOf(main())).not.toMatch(/Contratar/);
      expect(textOf(main().querySelector('a')!)).toBe('O seu pedido');
    });

    it('leaves out "Sobre" when there is nothing written', async () => {
      offers.get.mockResolvedValue({
        offer: OFFER,
        about: '',
        services: [],
        cities: [],
        hired: false,
      });

      await open(PATH);

      expect([...main().querySelectorAll('h2')].map(textOf)).not.toContain('Sobre');
    });

    it('goes back to the order when the proposal is gone', async () => {
      offers.get.mockRejectedValue(apiFailure(404, 'marketplace.proposal.not_found'));

      await open(PATH);

      expect(url()).toBe('/meus-pedidos/o-1');
    });

    it('says when it could not load, and tries again', async () => {
      offers.get.mockRejectedValueOnce(networkFailure());
      await open(PATH);
      expect(textOf(main().querySelector('[role="alert"]')!)).toBe(
        'Não deu para carregar o perfil agora.',
      );

      await press('Tentar de novo');

      expect(textOf(main().querySelector('h1')!)).toBe('Rafael P.');
    });
  });
});
