import { jest } from '@jest/globals';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { CatalogFake, fakeCatalog } from '../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeObjectUrls } from '../../../testing/object-urls';
import {
  OPEN_DETAIL,
  OPEN_ORDER,
  OpenOrdersFake,
  PROPOSAL,
  fakeOpenOrdersApi,
  professionalProfile,
  sentOf,
} from '../../../testing/professional-fakes';
import { addDays, dayOf } from '../../shared/util/calendar-day';
import { OpenOrderPage } from './open-order-page';
import { Proposal } from './open-order.models';
import { PanelPage } from './panel-page';
import { PanelStore } from './panel.store';

@Component({ template: 'outra tela' })
class Elsewhere {}

const ORDER_PATH = '/painel/pedidos/o-1';
const CLOSED = () => apiFailure(409, 'marketplace.proposal.order_closed');

/** O painel do profissional e o pedido aberto nele, com as mesmas rotas do app. */
describe('the panel of the professional', () => {
  let api: OpenOrdersFake;
  let auth: AuthStoreFake;
  let catalog: CatalogFake;
  let urls: Set<string>;
  let harness: RouterTestingHarness;
  const scrollTo = jest.fn();

  beforeEach(() => {
    api = fakeOpenOrdersApi();
    catalog = fakeCatalog();
    urls = fakeObjectUrls().open;
    scrollTo.mockClear();
    window.scrollTo = scrollTo;
  });

  afterEach(() => {
    document.body.innerHTML = '';
  });

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 3; i++) {
      await new Promise((resolve) => setTimeout(resolve));
      await harness.fixture.whenStable();
    }
  };
  const open = async (path: string, user: typeof USER | null = USER): Promise<void> => {
    installMatchMedia(false, true);
    auth = fakeAuthStore('authenticated', user);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'painel', component: PanelPage },
          { path: 'painel/pedidos/:id', component: OpenOrderPage },
          { path: '**', component: Elsewhere },
        ]),
        auth.provider,
        catalog.provider,
        ...api.providers,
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
  const alerts = (): string[] => [...document.querySelectorAll('[role="alert"]')].map(textOf);
  const badge = (): string | undefined =>
    document.querySelector('aside [aria-current="page"] .bg-accent')?.textContent.trim();
  const press = async (name: string, within: ParentNode = document): Promise<void> => {
    [...within.querySelectorAll<HTMLElement>('button, a')]
      .find((item) => textOf(item) === name || item.getAttribute('aria-label') === name)!
      .click();
    await settle();
  };

  describe('the lists', () => {
    it('shows the new orders with only the neighborhood, and how many there are', async () => {
      api.list.mockResolvedValue([
        OPEN_ORDER,
        {
          ...OPEN_ORDER,
          id: 'o-2',
          photos: 0,
          schedule: { timing: 'soon', date: null, period: null },
        },
        { ...OPEN_ORDER, id: 'o-3', photos: 1 },
      ]);

      await open('/painel');

      expect(textOf(main().querySelector('h1')!)).toBe('Olá, Marina');
      expect([...main().querySelectorAll('nav a')].map(textOf)).toEqual([
        '3Pedidos novos',
        '0Propostas enviadas',
      ]);
      expect(badge()).toBe('Pedidos novos: 3');
      const [first, second, third] = main().querySelectorAll('article');
      expect(textOf(first)).toContain('Elétrica · Chuveiro');
      expect(textOf(first)).toContain('Centro, Blumenau, SC');
      expect(textOf(first)).toContain('Ter, 5 de janeiro · qualquer horário');
      expect(textOf(first)).toMatch(/2 fotos/);
      expect(first.querySelector('a')!.getAttribute('href')).toBe(ORDER_PATH);
      expect(textOf(second)).toContain('O quanto antes');
      expect(textOf(second)).toContain('sem fotos');
      expect(textOf(third)).toMatch(/· 1 foto(?!s)/);
      expect(textOf(main())).toContain('Documento verificado');
    });

    it('changes to the sent proposals in the same page, each with its state', async () => {
      api.sent.mockResolvedValue([
        sentOf(),
        sentOf({ id: 'p-2', status: 'expired' }),
        sentOf({ id: 'p-3', status: 'order-cancelled' }),
      ]);
      await open('/painel');

      main().querySelectorAll<HTMLElement>('nav a')[1].click();
      await settle();

      expect(url()).toBe('/painel?aba=enviadas');
      expect(main().querySelector('nav [aria-current="page"]')?.textContent).toContain('enviadas');
      expect([...main().querySelectorAll('zf-chip')].slice(1).map(textOf)).toEqual([
        'Enviada',
        'A data passou',
        'Pedido cancelado',
      ]);
      const row = main().querySelector('a[href="/painel/pedidos/o-1"]')!;
      expect(textOf(row)).toContain('Ter, 5 de janeiro · manhã');
      expect(textOf(row)).toContain('R$ 210,00');
      expect(api.list).toHaveBeenCalledTimes(1);
    });

    it('says what to expect when there is nothing in either list', async () => {
      api.list.mockResolvedValue([]);
      await open('/painel', null);

      expect(textOf(main().querySelector('h1')!)).toBe('Olá');
      expect(auth.loadUser).toHaveBeenCalled();
      expect(textOf(main())).toContain('Nenhum pedido novo agora');
      expect(textOf(main())).toContain('um dos seus serviços em Blumenau ou Itajaí, o pedido');
      expect(textOf(main().querySelector('zf-info-card a')!)).toBe('Mudar serviços e cidades');
      expect(badge()).toBeUndefined();

      await harness.navigateByUrl('/painel?aba=enviadas');
      await settle();
      expect(textOf(main())).toContain('Nenhuma proposta enviada');
    });

    it('names no city while the catalog has not arrived', async () => {
      api.list.mockResolvedValue([]);
      catalog.become('loading');

      await open('/painel');

      expect(textOf(main())).toContain('um dos seus serviços em uma das suas cidades, o pedido');
    });

    it.each([
      ['incomplete', 'Falta enviar os seus documentos', '/atender/documentos'],
      ['in-review', 'Os pedidos aparecem depois da verificação', '/perfil'],
      ['needs-adjustment', 'Precisamos de um ajuste nos seus documentos', '/atender/documentos'],
    ] as const)(
      'with the documents %s, says so and asks for no order',
      async (status, title, link) => {
        api.profile.mockResolvedValue(professionalProfile(status));

        await open('/painel');

        expect(textOf(main().querySelector('h2')!)).toBe(title);
        expect(main().querySelector('zf-info-card a')!.getAttribute('href')).toBe(link);
        expect(main().querySelector('nav')).toBeNull();
        expect(api.list).not.toHaveBeenCalled();
        expect(textOf(main())).not.toContain('Documento verificado');
      },
    );

    it('takes who never said what they do to the first step', async () => {
      api.profile.mockRejectedValue(apiFailure(404, 'marketplace.professional_profile.not_found'));

      await open('/painel');

      expect(url()).toBe('/atender');
    });

    it('says when it could not load, and tries again', async () => {
      api.list.mockRejectedValueOnce(networkFailure());
      await open('/painel');
      expect(alerts()).toEqual(['Não deu para carregar o seu painel agora.']);

      await press('Tentar de novo');

      expect(main().querySelectorAll('article')).toHaveLength(1);
    });

    it('forgets everything when the person signs out, even what is still arriving', async () => {
      await open('/painel');
      const store = TestBed.inject(PanelStore);
      const late = deferred<readonly (typeof OPEN_ORDER)[]>();
      api.list.mockReturnValue(late.promise);
      const loading = store.load();
      await settle();

      auth.status.set('anonymous');
      await settle();
      late.resolve([OPEN_ORDER]);
      await loading;

      expect(store.orders()).toEqual([]);
      expect(store.profile()).toBeNull();
      expect(store.phase()).toBe('loading');
    });
  });

  describe('sending a proposal', () => {
    const field = (label: string): HTMLInputElement => {
      const found = [...document.querySelectorAll('label')].find((item) => textOf(item) === label)!;
      return document.getElementById(found.htmlFor) as HTMLInputElement;
    };
    const write = async (label: string, text: string): Promise<void> => {
      field(label).value = text;
      field(label).dispatchEvent(new Event('input'));
      await settle();
    };
    const mark = async (label: string): Promise<void> => {
      [...document.querySelectorAll('label')]
        .find((item) => textOf(item) === label)!
        .querySelector('input')!
        .click();
      await settle();
    };
    const send = async (): Promise<void> => {
      document.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      await settle();
    };
    const tomorrow = addDays(dayOf(new Date()), 1);
    const fill = async (): Promise<void> => {
      await write('Valor da proposta', '21000');
      await mark('Com material');
      await write('O que está incluso', '  Chuveiro novo, troca e teste. ');
      document.querySelector<HTMLElement>('zf-day-field button')!.click();
      await settle();
      const day = document.querySelector<HTMLElement>(`[data-day="${tomorrow}"]`);
      if (day === null) {
        // Amanhã já é outro mês.
        await press('Próximo mês');
      }
      document.querySelector<HTMLElement>(`[data-day="${tomorrow}"]`)!.click();
      await settle();
      await mark('Manhã');
    };

    it('shows the order without the address, and the photos open larger', async () => {
      await open(ORDER_PATH, null);

      expect(api.get).toHaveBeenCalledWith('o-1');
      expect(textOf(main().querySelector('h1')!)).toBe('Enviar proposta');
      expect(textOf(main())).toContain('Marina S. · Centro, Blumenau, SC');
      expect([...main().querySelectorAll('dt')].map(textOf)).toEqual([
        'O que você precisa?',
        'Quais cômodos?',
        'Como é o imóvel?',
        'Descrição',
        'Quando',
        'Fotos (toque para ampliar)',
      ]);
      expect(textOf(main())).toContain('O cliente prefere ter, 5 de janeiro · qualquer horário.');
      expect(badge()).toBe('Pedidos novos: 1');
      expect(api.photo.mock.calls).toEqual([
        ['o-1', 1],
        ['o-1', 2],
      ]);
      await press('Ampliar a foto 2');
      expect(textOf(dialog()!.querySelector('h2')!)).toBe('Foto 2 do pedido');

      await harness.navigateByUrl('/');
      expect(urls.size).toBe(0);
    });

    it.each([
      ['soon', 'O cliente quer o quanto antes.'],
      ['flexible', 'O cliente é flexível com a data.'],
    ] as const)('says when the client wants it: %s', async (timing, text) => {
      api.get.mockResolvedValue({
        ...OPEN_DETAIL,
        photos: 0,
        schedule: { timing, date: null, period: null },
      });

      await open(ORDER_PATH);

      expect(textOf(document.querySelector('form')!)).toContain(text);
    });

    it('says everything that is missing only after trying, and refuses a contact', async () => {
      await open(ORDER_PATH);
      expect(alerts()).toEqual([]);

      await send();
      expect(alerts()).toEqual([
        'Digite o valor, a partir de R$ 10,00.',
        'Escolha uma resposta.',
        'Conte o que está incluso, com pelo menos 10 letras.',
        'Escolha a data.',
        'Faltam 4 itens. Veja o que está em vermelho.',
      ]);

      await fill();
      expect(alerts()).toEqual([]);
      expect(field('Valor da proposta').value).toBe('R$ 210,00');
      await write('O que está incluso', 'Me chama no 47 90000-0000');
      expect(alerts()).toEqual([
        'Tire telefone, e-mail ou link. O contato é liberado depois do pagamento.',
        'Falta 1 item. Veja o que está em vermelho.',
      ]);
      await write('Valor da proposta', '999');
      expect(alerts()[0]).toBe('Digite o valor, a partir de R$ 10,00.');
      await send();
      expect(api.submit).not.toHaveBeenCalled();
    });

    it('sends it once, and shows it in the place of the form', async () => {
      const answer = deferred<Proposal>();
      api.submit.mockReturnValue(answer.promise);
      await open(ORDER_PATH);
      await fill();
      api.list.mockResolvedValue([]);

      await send();
      await send();
      answer.resolve(PROPOSAL);
      await settle();

      expect(api.submit).toHaveBeenCalledTimes(1);
      expect(api.submit).toHaveBeenCalledWith('o-1', {
        id: expect.any(String),
        priceCents: 21_000,
        includesMaterial: true,
        details: 'Chuveiro novo, troca e teste.',
        date: tomorrow,
        period: 'morning',
      });
      expect(textOf(main().querySelector('[role="status"]')!)).toBe(
        'Proposta enviada. O cliente já pode ver.',
      );
      expect(textOf(main().querySelector('h1')!)).toBe('Elétrica · Chuveiro');
      expect(document.querySelector('form')).toBeNull();
      expect(textOf(main())).toContain('R$ 210,00com material');
      expect(scrollTo).toHaveBeenCalledWith({ top: 0 });
      expect(badge()).toBeUndefined();
    });

    it('keeps everything when it could not send, and tries again with the same id', async () => {
      api.submit.mockRejectedValueOnce(networkFailure());
      await open(ORDER_PATH);
      await fill();
      await mark('Só mão de obra');

      await send();
      expect(alerts()).toEqual([
        'Não conseguimos enviar a sua proposta agora. Confira sua conexão e tente de novo.',
      ]);
      await send();

      const [[, first], [, second]] = api.submit.mock.calls;
      expect(second).toEqual(first);
      expect(first.includesMaterial).toBe(false);
    });

    it('asks for another day when the server says it does not fit any more', async () => {
      api.submit.mockRejectedValueOnce(apiFailure(400, 'marketplace.proposal.schedule_invalid'));
      await open(ORDER_PATH);
      await fill();

      await send();

      expect(alerts()).toContain('Escolha a data.');
    });

    it('says that the order was closed while the person was writing', async () => {
      api.submit.mockRejectedValueOnce(CLOSED());
      await open(ORDER_PATH);
      await fill();
      api.get.mockRejectedValue(CLOSED());

      await send();

      expect(textOf(main())).toContain('Este pedido não está mais aberto');
      expect(document.querySelector('form')).toBeNull();
      expect(textOf(main().querySelector('zf-info-card a')!)).toBe('Ver pedidos novos');
      expect(api.list).toHaveBeenCalledTimes(2);
    });

    it('shows the proposal that was already sent in another tab', async () => {
      api.submit.mockRejectedValueOnce(apiFailure(409, 'marketplace.proposal.already_sent'));
      await open(ORDER_PATH);
      await fill();
      api.get.mockResolvedValue({ ...OPEN_DETAIL, proposal: PROPOSAL });

      await send();

      expect(textOf(main())).toContain('A sua proposta');
      expect(textOf(main())).not.toContain('Proposta enviada. O cliente já pode ver.');
    });
  });

  describe('a sent proposal', () => {
    const withProposal = (status: Proposal['status'] = 'sent'): void => {
      api.get.mockResolvedValue({ ...OPEN_DETAIL, proposal: { ...PROPOSAL, status } });
    };

    it('is withdrawn only after the person confirms, and the list says so', async () => {
      withProposal();
      await open(ORDER_PATH);
      expect(main().querySelector('a')!.getAttribute('href')).toBe('/painel?aba=enviadas');

      await press('Retirar proposta', main());
      await press('Manter', dialog()!);
      expect(dialog()).toBeNull();
      expect(api.withdraw).not.toHaveBeenCalled();

      await press('Retirar proposta', main());
      await press('Retirar proposta', dialog()!);

      expect(api.withdraw).toHaveBeenCalledWith('p-1');
      expect(url()).toBe('/painel?aba=enviadas');
      expect(textOf(main().querySelector('[role="status"]')!)).toBe('Proposta retirada.');
    });

    it('stays when it could not be withdrawn', async () => {
      withProposal('expired');
      api.withdraw.mockRejectedValueOnce(networkFailure());
      await open(ORDER_PATH);
      expect(textOf(main().querySelector('zf-proposal-status-chip')!)).toBe('A data passou');

      await press('Retirar proposta', main());
      await press('Retirar proposta', dialog()!);

      expect(alerts()).toEqual([
        'Não conseguimos retirar agora. Confira sua conexão e tente de novo.',
      ]);
      expect(url()).toBe(ORDER_PATH);
    });

    it('has nothing to withdraw when the order was cancelled', async () => {
      withProposal('order-cancelled');

      await open(ORDER_PATH);

      expect(textOf(main().querySelector('zf-proposal-status-chip')!)).toBe('Pedido cancelado');
      expect(textOf(main())).not.toContain('Retirar proposta');
    });
  });

  it.each([
    [404, 'marketplace.order.not_found'],
    [403, 'marketplace.professional.not_verified'],
  ])('goes back to the panel when the order is not for them (%i)', async (status, code) => {
    api.get.mockRejectedValue(apiFailure(status, code));

    await open(ORDER_PATH);

    expect(url()).toBe('/painel');
  });

  it('says when the order could not be loaded, and tries again', async () => {
    api.get.mockRejectedValueOnce(networkFailure());
    await open(ORDER_PATH);
    expect(alerts()).toEqual(['Não deu para carregar o pedido agora.']);

    await press('Tentar de novo');

    expect(document.querySelector('form')).not.toBeNull();
  });
});
