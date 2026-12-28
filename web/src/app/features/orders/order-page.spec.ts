import { jest } from '@jest/globals';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AddressFake, BLUMENAU, CHAPECO, fakeAddressApi } from '../../../testing/address-fakes';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { CATALOG, CatalogFake, fakeCatalog } from '../../../testing/catalog-fakes';
import { chooseFiles, photoFile } from '../../../testing/file-events';
import { installMatchMedia } from '../../../testing/match-media';
import { fakeObjectUrls } from '../../../testing/object-urls';
import { ORDER, OrdersFake, QUESTIONS, fakeOrdersApi } from '../../../testing/order-fakes';
import { AuthStatus } from '../../core/auth/auth.store';
import { addDays, dayOf, sayDay } from '../../shared/util/calendar-day';
import { PhotoFiles } from '../../shared/util/photo-files';
import { OrderDraft } from './order-draft';
import { OrderPage } from './order-page';
import { Order } from './order.models';

@Component({ template: 'outra tela' })
class Elsewhere {}

const SEND_FAILED =
  'Não conseguimos enviar o seu pedido agora. Confira sua conexão e tente de novo.';

/** A página do pedido como a pessoa a vê, com o rascunho de verdade atrás dela. */
describe('OrderPage', () => {
  let orders: OrdersFake;
  let address: AddressFake;
  let auth: AuthStoreFake;
  let catalog: CatalogFake;
  let harness: RouterTestingHarness;
  let urls: Set<string>;
  const scrollTo = jest.fn();
  const photos = {
    open: jest.fn<PhotoFiles['open']>(),
    fit: jest.fn<PhotoFiles['fit']>(),
    close: jest.fn<PhotoFiles['close']>(),
  };

  beforeEach(() => {
    orders = fakeOrdersApi();
    address = fakeAddressApi();
    catalog = fakeCatalog();
    urls = fakeObjectUrls().open;
    window.scrollTo = scrollTo;
    jest.clearAllMocks();
    photos.open.mockResolvedValue({
      url: 'blob:x',
      image: new Image(),
      size: { width: 10, height: 10 },
    });
    photos.fit.mockResolvedValue(new Blob(['foto'], { type: 'image/jpeg' }));
  });

  afterEach(() => {
    document.body.innerHTML = '';
  });

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 4; i++) {
      await new Promise((resolve) => setTimeout(resolve));
      await harness.fixture.whenStable();
    }
  };

  const open = async (
    status: AuthStatus = 'authenticated',
    { wide = true, prepare }: { wide?: boolean; prepare?: (draft: OrderDraft) => void } = {},
  ): Promise<void> => {
    installMatchMedia(false, wide);
    auth = fakeAuthStore(status, status === 'authenticated' ? USER : null);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'pedir', component: OrderPage },
          { path: '**', component: Elsewhere },
        ]),
        auth.provider,
        catalog.provider,
        address.provider,
        orders.provider,
        { provide: PhotoFiles, useValue: photos },
      ],
    });
    prepare?.(TestBed.inject(OrderDraft));
    harness = await RouterTestingHarness.create();
    document.body.appendChild(harness.fixture.nativeElement as HTMLElement);
    await harness.navigateByUrl('/pedir');
    await settle();
  };

  const $ = (selector: string): HTMLElement | null => document.querySelector(selector);
  const $$ = (selector: string): HTMLElement[] => [
    ...document.querySelectorAll<HTMLElement>(selector),
  ];
  const url = (): string => TestBed.inject(Router).url;
  const alerts = (): string[] => $$('main [role="alert"]').map(textOf);
  const titles = (): string[] => $$('main h2, main h3').map(textOf);
  const field = (label: string): HTMLInputElement => {
    const found = $$('label').find((item) => textOf(item) === label) as HTMLLabelElement;
    return document.getElementById(found.htmlFor) as HTMLInputElement;
  };
  const write = async (input: HTMLInputElement, text: string): Promise<void> => {
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const mark = async (label: string): Promise<void> => {
    $$('main label')
      .find((item) => textOf(item) === label)!
      .querySelector('input')!
      .click();
    await settle();
  };
  const press = async (name: string): Promise<void> => {
    $$('button, a')
      .find((item) => textOf(item) === name || item.getAttribute('aria-label') === name)!
      .click();
    await settle();
  };
  const when = async (title: string): Promise<void> => {
    $$('[role="radio"]')
      .find((item) => textOf(item).startsWith(title))!
      .click();
    await settle();
  };
  const send = async (): Promise<void> => {
    $('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  };
  const fromHome = (draft: OrderDraft): void => {
    draft.start('electrical', 'electrical-shower', BLUMENAU);
  };
  const number = (): HTMLInputElement =>
    $('input[aria-labelledby="question-q-number"]') as HTMLInputElement;

  /** Tudo o que é obrigatório, a partir do serviço e do CEP que vieram da Home. */
  const fill = async (): Promise<void> => {
    await mark('Trocar');
    await mark('Sala');
    await write(number(), '2');
    await mark('Apartamento');
    await write(field('Número'), '120');
    await write(field('Descrição'), 'O chuveiro parou de esquentar.');
    await when('O quanto antes');
  };

  describe('the service', () => {
    it('comes from the home page with its questions and the address, and can be changed', async () => {
      await open('anonymous', { prepare: fromHome });

      expect(textOf($('[aria-label="Serviço escolhido"]')!)).toContain('ElétricaChuveiro');
      expect(orders.questions).toHaveBeenLastCalledWith('electrical-shower');
      expect(address.find).not.toHaveBeenCalled();
      expect(field('CEP').value).toBe('89010-100');
      expect(textOf($('zf-order-place [role="status"]')!)).toBe(
        'Rua XV de Novembro · Centro · Blumenau, SC',
      );
      expect(titles()).toContain('Conte mais sobre o serviço');
      expect(titles()).not.toContain('Qual serviço?');

      await press('Trocar');
      expect(titles()).toEqual(
        expect.arrayContaining(['Qual serviço?', 'O que precisa ser feito?']),
      );
      await mark('Luminárias');
      expect(textOf($('[aria-label="Serviço escolhido"]')!)).toContain('ElétricaLuminárias');
      expect(orders.questions).toHaveBeenLastCalledWith('electrical-light-fixtures');
      expect(field('CEP').value).toBe('89010-100');
    });

    it('is asked here when nothing was chosen, and the questions of every service are already there', async () => {
      await open('anonymous');
      expect(orders.questions).toHaveBeenCalledWith(null);
      expect(titles()).toEqual([
        'Qual serviço?',
        'Onde vai ser?',
        'Como é o imóvel?',
        'Descreva o que você precisa',
        'Fotos',
        'Quando?',
      ]);

      await send();
      expect(alerts()[0]).toBe('Escolha a categoria e o serviço.');
      await mark('Pintura');
      expect(alerts()[0]).toBe('Escolha o serviço.');
      await mark('Paredes e tetos');
      expect(titles()[0]).toBe('Conte mais sobre o serviço');
    });

    it('offers to try again when the services or the questions did not arrive', async () => {
      catalog.become('failed');
      orders.questions.mockRejectedValueOnce(networkFailure());
      await open('anonymous');
      expect(alerts()).toEqual([
        'Não deu para carregar os serviços agora.',
        'Não deu para carregar as perguntas deste serviço agora.',
      ]);

      catalog.become(CATALOG);
      $$('zf-order-page form > div button')[0].click();
      await settle();

      expect(alerts()).toEqual([]);
      expect(titles()).toContain('Como é o imóvel?');
    });

    it('shows only the questions of the last service chosen', async () => {
      const slow = deferred<typeof QUESTIONS>();
      await open('anonymous');
      orders.questions.mockReturnValueOnce(slow.promise);
      await mark('Elétrica');
      await mark('Chuveiro');
      await press('Trocar');
      await mark('Luminárias');
      slow.resolve({ ...QUESTIONS, own: [{ ...QUESTIONS.own[0], text: 'Pergunta velha?' }] });
      await settle();

      expect(titles()).not.toContain('Pergunta velha?');
      expect(titles()).toContain('O que você precisa?');
    });
  });

  describe('sending', () => {
    it('says everything that is missing, each thing in its place, and counts it', async () => {
      await open('authenticated', { prepare: fromHome });

      await send();

      expect(alerts()).toEqual([
        'Escolha uma resposta.',
        'Escolha uma resposta.',
        'Diga quantos.',
        'Diga o número. Se não tiver, escreva S/N.',
        'Escolha uma resposta.',
        'Conte um pouco mais, com pelo menos 10 letras.',
        'Escolha quando.',
        'Faltam 7 itens. Veja o que está em vermelho.',
      ]);
      expect(number().getAttribute('aria-describedby')).toBe('question-q-number-problem');
      expect(orders.submit).not.toHaveBeenCalled();

      await fill();
      expect(alerts()).toEqual([]);
    });

    it('refuses a phone or a link where the professionals read', async () => {
      const contact = 'Tire telefone, e-mail ou link. O contato é liberado depois do pagamento.';
      await open('authenticated', { prepare: fromHome });
      await fill();
      await write(field('Descrição'), 'Me chama no 47 90000-0000, por favor.');
      await write($('input[aria-labelledby="question-q-text"]') as HTMLInputElement, 'loja.com');

      await send();

      expect(alerts()).toEqual([contact, contact, 'Faltam 2 itens. Veja o que está em vermelho.']);
      expect(orders.submit).not.toHaveBeenCalled();

      await write(field('Descrição'), 'O chuveiro de 5500 W parou.');
      await write($('input[aria-labelledby="question-q-text"]') as HTMLInputElement, 'Marca X');
      orders.submit.mockRejectedValueOnce(apiFailure(400, 'marketplace.order.contact'));
      await send();
      expect(alerts()).toEqual([contact]);
    });

    it('sends what the person chose and wrote, and says what happens now', async () => {
      await open('authenticated', { prepare: fromHome });
      await fill();
      await write($('input[aria-labelledby="question-q-text"]') as HTMLInputElement, 'Lorenzetti');
      await write(field('Complemento (opcional)'), ' Apto 302 ');

      await send();

      expect(orders.submit).toHaveBeenCalledTimes(1);
      const [input, files] = orders.submit.mock.calls[0];
      expect(files).toEqual([]);
      expect(input.id).toMatch(/^[0-9a-f-]{36}$/);
      expect(input).toEqual({
        id: input.id,
        service: 'electrical-shower',
        answers: [
          { questionId: 'q-need', values: ['Trocar'] },
          { questionId: 'q-many', values: ['Sala'] },
          { questionId: 'q-number', values: ['2'] },
          { questionId: 'q-text', values: ['Lorenzetti'] },
          { questionId: 'q-home', values: ['Apartamento'] },
        ],
        postalCode: '89010100',
        street: null,
        neighborhood: null,
        number: '120',
        complement: 'Apto 302',
        description: 'O chuveiro parou de esquentar.',
        timing: 'soon',
        date: null,
        period: null,
      });
      expect(textOf($('h1')!)).toBe('Seu pedido');
      expect(textOf($('zf-order-sent')!)).toContain('profissionais verificados de Blumenau');
      expect($$('zf-order-sent dl > div').map(textOf)).toEqual([
        'Serviço:Elétrica · Chuveiro',
        'Onde:Centro, Blumenau, SC',
        'Quando:Ter, 5 de janeiro · qualquer horário',
      ]);
      expect($$('zf-order-sent a').map((a) => a.getAttribute('href'))).toEqual([
        '/meus-pedidos',
        '/',
      ]);
      expect(scrollTo).toHaveBeenCalled();

      // Voltar à página começa outro pedido, em branco.
      await harness.navigateByUrl('/');
      await harness.navigateByUrl('/pedir');
      await settle();
      expect(titles()).toContain('Qual serviço?');
      expect(field('Descrição').value).toBe('');
    });

    it('sends once, however many times the button is touched', async () => {
      const answer = deferred<Order>();
      orders.submit.mockReturnValue(answer.promise);
      await open('authenticated', { prepare: fromHome });
      await fill();

      await send();
      await send();
      expect($('button[type="submit"]')!.getAttribute('aria-busy')).toBe('true');
      answer.resolve(ORDER);
      await settle();

      expect(orders.submit).toHaveBeenCalledTimes(1);
      expect(textOf($('h1')!)).toBe('Seu pedido');
    });

    it('keeps everything when it could not send, and tries again with the same id', async () => {
      orders.submit.mockRejectedValueOnce(networkFailure());
      await open('authenticated', { prepare: fromHome });
      await fill();

      await send();
      expect(alerts()).toEqual([SEND_FAILED]);
      expect(field('Descrição').value).toBe('O chuveiro parou de esquentar.');

      await send();
      const [first, second] = orders.submit.mock.calls.map(([input]) => input.id);
      expect(second).toBe(first);
    });

    it.each([
      ['too_many_open', 409, 'Você já tem 10 pedidos abertos.'],
      ['answers_invalid', 400, 'As perguntas deste serviço mudaram.'],
      ['photos_invalid', 400, 'Não conseguimos ler uma das fotos.'],
    ])('says why the server refused it (%s)', async (code, status, text) => {
      orders.submit.mockRejectedValueOnce(apiFailure(status, `marketplace.order.${code}`));
      await open('authenticated', { prepare: fromHome });
      await fill();
      orders.questions.mockClear();

      await send();

      expect(alerts()).toHaveLength(1);
      expect(alerts()[0]).toContain(text);
      expect(orders.questions).toHaveBeenCalledTimes(code === 'answers_invalid' ? 1 : 0);
    });

    it('asks for another service when it was turned off meanwhile', async () => {
      orders.submit.mockRejectedValueOnce(apiFailure(409, 'marketplace.order.service_unavailable'));
      await open('authenticated', { prepare: fromHome });
      await fill();
      catalog.load.mockClear();

      await send();

      expect(catalog.load).toHaveBeenCalled();
      expect(alerts()[0]).toBe('Escolha o serviço.');
    });

    it('says that the city is not served any more when it was turned off meanwhile', async () => {
      orders.submit.mockRejectedValueOnce(apiFailure(409, 'marketplace.order.city_not_served'));
      await open('authenticated', { prepare: fromHome });
      await fill();

      await send();

      expect(textOf($('zf-order-place [role="status"]')!)).toContain(
        'Ainda não atendemos Blumenau.',
      );
      expect(alerts()).toEqual([
        'Use um CEP de uma cidade que já atendemos.',
        'Falta 1 item. Veja o que está em vermelho.',
      ]);
    });
  });

  describe('for someone who has not signed in', () => {
    it('goes through the sign-in page only when sending, and comes back with everything kept', async () => {
      await open('anonymous', { prepare: fromHome });
      await fill();

      await send();
      expect(url()).toBe('/entrar?voltar=%2Fpedir');
      expect(orders.submit).not.toHaveBeenCalled();

      auth.status.set('authenticated');
      await harness.navigateByUrl('/pedir');
      await settle();
      expect(textOf($('form > [role="status"]')!)).toBe(
        'Você entrou, e o seu pedido continua aqui. Confira e envie.',
      );
      expect(field('Descrição').value).toBe('O chuveiro parou de esquentar.');

      await send();
      expect(orders.submit).toHaveBeenCalledTimes(1);
    });

    it('goes there too when the session ended meanwhile, without losing the order', async () => {
      // Como no app: a sessão some do navegador antes de o erro chegar a quem enviou.
      const answer = deferred<Order>();
      orders.submit.mockReturnValueOnce(answer.promise);
      await open('authenticated', { prepare: fromHome });
      await fill();

      await send();
      auth.status.set('anonymous');
      await settle();
      answer.reject(apiFailure(401, 'identity.session.invalid'));
      await settle();

      expect(url()).toBe('/entrar?voltar=%2Fpedir');
      expect(TestBed.inject(OrderDraft).description()).toBe('O chuveiro parou de esquentar.');
    });

    it('forgets the order when the person signs out', async () => {
      await open('authenticated', { prepare: fromHome });
      await fill();
      const draft = TestBed.inject(OrderDraft);

      auth.status.set('anonymous');
      await settle();

      expect(draft.description()).toBe('');
      expect(draft.search.postalCode()).toBe('');
      expect(draft.service()).toBeNull();
    });
  });

  describe('starting from the home page', () => {
    it('keeps an order that was half written when it is the same service, and starts another otherwise', async () => {
      await open('anonymous', { prepare: fromHome });
      await write(field('Descrição'), 'Metade do texto.');
      const draft = TestBed.inject(OrderDraft);

      draft.start('electrical', 'electrical-shower', CHAPECO);
      expect(draft.description()).toBe('Metade do texto.');
      expect(draft.search.address()).toEqual(CHAPECO);

      draft.start('painting', 'painting-walls-and-ceilings', BLUMENAU);
      expect(draft.description()).toBe('');
      expect(draft.service()?.name).toBe('Paredes e tetos');
    });
  });

  describe('the place', () => {
    it('asks for the street and the neighborhood when the postal code is of the whole city', async () => {
      address.find.mockResolvedValue({
        ...BLUMENAU,
        postalCode: '88220000',
        city: 'Itapema',
        street: null,
        neighborhood: null,
      });
      await open('authenticated', { prepare: fromHome });
      await fill();
      await write(field('CEP'), '88220-000');
      expect(textOf($('zf-order-place')!)).toContain('Este CEP vale para a cidade toda.');

      await write(field('Rua'), 'Rua 240');
      await send();
      expect(alerts()[0]).toBe('Diga a rua e o bairro.');
      expect(field('Rua').getAttribute('aria-invalid')).toBeNull();
      expect(field('Bairro').getAttribute('aria-invalid')).toBe('true');

      await write(field('Bairro'), 'Meia Praia');
      await send();
      expect(orders.submit.mock.calls[0][0]).toMatchObject({
        postalCode: '88220000',
        street: 'Rua 240',
        neighborhood: 'Meia Praia',
      });
    });

    it('offers the waiting list in a city we do not serve yet, and does not send', async () => {
      await open('authenticated', { prepare: fromHome });
      await fill();
      await write(field('CEP'), '89801-000');

      expect(($('zf-order-place a') as HTMLAnchorElement).getAttribute('href')).toBe(
        '/lista-de-espera/4204202',
      );
      expect(alerts()).toEqual([]);

      await send();
      expect(orders.submit).not.toHaveBeenCalled();
    });

    it('says at once that the postal code does not exist', async () => {
      address.find.mockRejectedValue(apiFailure(404, 'marketplace.postal_code.not_found'));
      await open('anonymous');

      await write(field('CEP'), '99999999');

      expect(alerts()).toEqual(['Não achamos esse CEP. Confira os números.']);
      expect(field('CEP').getAttribute('aria-describedby')).toBe('place-problem');
    });
  });

  describe('the questions', () => {
    it('take only whole numbers, without zeros in front, and say what is optional', async () => {
      await open('anonymous', { prepare: fromHome });

      await write(number(), '0a12');
      expect(number().value).toBe('12');
      await write(number(), 'x');
      expect(number().value).toBe('');

      const fields = $$('zf-question-field').map(textOf);
      expect(fields[1]).toContain('Marque quantas quiser.');
      expect(fields[3]).toContain('Opcional.');
    });
  });

  describe('the photos', () => {
    const input = (): HTMLInputElement => $('input[type="file"]') as HTMLInputElement;

    it('are prepared here and go with the order', async () => {
      await open('authenticated', { prepare: fromHome });
      await fill();
      chooseFiles(input(), [photoFile('a.jpg'), photoFile('b.png', 'image/png')]);
      await settle();

      expect($$('zf-order-photos img').map((img) => img.getAttribute('alt'))).toEqual([
        'Foto 1',
        'Foto 2',
      ]);
      expect(photos.fit).toHaveBeenCalledWith(expect.anything(), 1600);
      expect(photos.close).toHaveBeenCalledTimes(2);

      await press('Tirar a foto 1');
      expect($$('zf-order-photos img')).toHaveLength(1);
      expect(urls.size).toBe(1);

      await send();
      expect(orders.submit.mock.calls[0][1]).toHaveLength(1);
      expect(urls.size).toBe(0);
    });

    it('are at most five: the others are left out', async () => {
      await open('anonymous');

      chooseFiles(
        input(),
        Array.from({ length: 7 }, () => photoFile()),
      );
      await settle();

      expect($$('zf-order-photos img')).toHaveLength(5);
      expect($('input[type="file"]')).toBeNull();
      expect(textOf($('zf-order-photos')!)).toContain('as outras ficaram de fora');
    });

    it.each([
      [
        'too big',
        photoFile('g.jpg', 'image/jpeg', 11 * 1024 * 1024),
        'Uma foto tem mais de 10 MB.',
      ],
      ['not a photo', photoFile('v.mp4', 'video/mp4'), 'Um arquivo não é uma foto JPG ou PNG.'],
      ['broken', photoFile('b.jpg'), 'Um arquivo não é uma foto JPG ou PNG.'],
    ])('do not let the order go with one that is %s', async (kind, file, text) => {
      if (kind === 'broken') {
        photos.open.mockRejectedValue(new Error('não abre'));
      }
      await open('authenticated', { prepare: fromHome });
      await fill();
      chooseFiles(input(), [file]);
      await settle();
      expect(alerts()[0]).toContain(text);

      await send();
      expect(orders.submit).not.toHaveBeenCalled();

      await press('Tirar a foto 1');
      await send();
      expect(orders.submit).toHaveBeenCalledTimes(1);
    });
  });

  describe('the date', () => {
    const today = dayOf(new Date());
    const dateField = (): HTMLElement => $('zf-day-field button')!;

    it('is chosen in a calendar under the field on the web, with the part of the day', async () => {
      await open('authenticated', { prepare: fromHome });
      await fill();
      await when('Escolher uma data');
      await send();
      expect(alerts()[0]).toBe('Escolha a data.');

      dateField().click();
      await settle();
      expect($('zf-order-when [role="dialog"]')!.getAttribute('aria-label')).toBe('Escolha a data');
      expect((document.activeElement as HTMLElement).dataset['day']).toBe(today);

      document.activeElement!.dispatchEvent(
        new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }),
      );
      await settle();
      expect($('zf-calendar')).toBeNull();
      expect(document.activeElement).toBe(dateField());

      dateField().click();
      await settle();
      $(`[data-day="${today}"]`)!.click();
      await settle();
      expect(textOf(dateField())).toBe(sayDay(today));
      expect($('zf-calendar')).toBeNull();

      await mark('Manhã');
      await send();
      expect(orders.submit.mock.calls[0][0]).toMatchObject({
        timing: 'date',
        date: today,
        period: 'morning',
      });
    });

    it('closes the calendar when the person touches outside it', async () => {
      await open('anonymous');
      await when('Escolher uma data');
      dateField().click();
      await settle();

      $('h1')!.click();
      await settle();

      expect($('zf-calendar')).toBeNull();
    });

    it('is chosen in a sheet on the phone', async () => {
      await open('anonymous', { wide: false });
      await when('Escolher uma data');
      dateField().click();
      await settle();

      expect(textOf($('[role="dialog"] h2')!)).toBe('Escolha a data');
      expect(textOf($('zf-overlay')!)).toContain('Hoje é ');
      await press('Próximo mês');
      expect($('zf-overlay')).not.toBeNull();
      await press('Fechar');
      expect($('zf-overlay')).toBeNull();
    });

    it('has to be chosen again when the server says it does not fit any more', async () => {
      orders.submit.mockRejectedValueOnce(apiFailure(400, 'marketplace.order.schedule_invalid'));
      await open('authenticated', { prepare: fromHome });
      await fill();
      await when('Escolher uma data');
      TestBed.inject(OrderDraft).date.set(addDays(today, 1));

      await send();

      expect(alerts()[0]).toBe('Escolha a data.');
    });
  });
});
