import { jest } from '@jest/globals';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { USER, apiFailure, deferred, networkFailure } from '../../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../../testing/auth-store-fake';
import { ADMIN_CATALOG, withCategory } from '../../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../../testing/match-media';
import { ProblemCodes } from '../../../core/http/problem';
import { AdminCatalogApi } from './admin-catalog.api';
import { AdminCatalog, AdminCategory, Municipality } from './admin-catalog.models';
import { CatalogPage } from './catalog-page';
import { SEARCH_WAIT_MS } from './city-window';

@Component({ template: 'outra tela' })
class Elsewhere {}

type ApiMock = { [K in keyof AdminCatalogApi]: jest.Mock<AdminCatalogApi[K]> };

const TRY_AGAIN = 'Não deu para salvar agora. Confira a conexão e tente de novo.';
const GARDENING: AdminCategory = {
  code: 'jardinagem',
  name: 'Jardinagem',
  description: 'Poda e corte de grama.',
  icon: 'leaf',
  active: false,
  professionals: 0,
  services: [],
};
const WITH_GARDENING: AdminCatalog = {
  ...ADMIN_CATALOG,
  categories: [...ADMIN_CATALOG.categories, GARDENING],
};
const TIMBO: Municipality = { ibgeCode: 4218202, name: 'Timbó', state: 'SC' };

describe('CatalogPage', () => {
  let api: ApiMock;
  let harness: RouterTestingHarness;

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 4; i++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      harness.detectChanges();
    }
    await harness.fixture.whenStable();
  };

  const render = async (address = '/admin/servicos', wide = true): Promise<void> => {
    installMatchMedia(false, wide);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: 'admin/servicos',
            component: CatalogPage,
            canDeactivate: [(page: CatalogPage) => page.canLeave()],
          },
          { path: '**', component: Elsewhere },
        ]),
        fakeAuthStore('authenticated', { ...USER, name: 'Aurel Teixeira', roles: ['admin'] })
          .provider,
        { provide: AdminCatalogApi, useValue: api },
      ],
    });
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(address);
    document.body.appendChild(harness.fixture.nativeElement as HTMLElement);
    await settle();
  };

  const $ = (selector: string): HTMLElement | null => document.body.querySelector(selector);
  const $$ = (selector: string): HTMLElement[] => [
    ...document.body.querySelectorAll<HTMLElement>(selector),
  ];
  const click = async (element: HTMLElement | null | undefined): Promise<void> => {
    expect(element).toBeTruthy();
    element!.click();
    await settle();
  };
  const button = (name: string): HTMLElement | undefined =>
    $$('button').find((el) => (el.getAttribute('aria-label') ?? textOf(el)) === name);
  const press = (name: string): Promise<void> => click(button(name));
  const field = (label: string): HTMLInputElement =>
    ($$('label')
      .filter((el) => textOf(el) === label)
      .map((el) => $(`#${el.getAttribute('for') ?? ''}`))
      .find((el) => el !== null) ?? $(`input[aria-label="${label}"]`)) as HTMLInputElement;
  const write = async (label: string, value: string): Promise<void> => {
    field(label).value = value;
    field(label).dispatchEvent(new Event('input'));
    await settle();
  };
  const submit = async (scope = 'zf-admin-shell'): Promise<void> => {
    $(`${scope} form`)!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  };
  const flip = (name: string): Promise<void> => press(`Mostrar ${name} para os clientes`);
  const isOn = (label: string): boolean => button(label)?.getAttribute('aria-checked') === 'true';
  const url = (): string => TestBed.inject(Router).url;
  const alerts = (): string[] => $$('[role="alert"]').map(textOf);
  const notice = (): string => $$('p[role="status"]').map(textOf).join('');
  const dialog = (): HTMLElement | null => $('[role="dialog"]');
  const dialogTitle = (): string => textOf(dialog()!.querySelector('h2')!);
  const formTitle = (): string => textOf($('zf-form-heading h2')!);
  const questionRows = (): string[] =>
    $$('zf-service-form button[aria-label^="Editar: "]').map((el) =>
      el.getAttribute('aria-label')!.replace('Editar: ', ''),
    );
  const chooseKind = (name: string): Promise<void> =>
    click($$('zf-question-window label').find((el) => textOf(el).startsWith(name)));

  beforeEach(() => {
    const answer = () => jest.fn(() => Promise.resolve(ADMIN_CATALOG));
    api = {
      get: answer(),
      createCategory: answer(),
      updateCategory: answer(),
      moveCategory: answer(),
      setCategoryActive: answer(),
      createService: answer(),
      updateService: answer(),
      setServiceActive: answer(),
      saveCommonQuestions: answer(),
      searchMunicipalities: jest
        .fn<AdminCatalogApi['searchMunicipalities']>()
        .mockResolvedValue([TIMBO]),
      addCity: answer(),
      setCityActive: answer(),
    };
  });

  afterEach(() => {
    jest.restoreAllMocks();
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  describe('the page', () => {
    it('has the title, the menu on "Serviços" and the three tabs', async () => {
      await render();

      expect(textOf($('h1')!)).toBe('Serviços e cidades');
      expect(textOf($('aside a[aria-current="page"]')!)).toBe('Serviços');
      expect($$('[role="tab"]').map(textOf)).toEqual([
        'Serviços',
        'Perguntas para todos',
        'Cidades',
      ]);
      expect($$('[role="tab"]').map((tab) => tab.getAttribute('aria-selected'))).toEqual([
        'true',
        'false',
        'false',
      ]);
      expect($('[role="tabpanel"]')?.getAttribute('aria-labelledby')).toBe('tab-servicos');
      expect($('#tab-servicos')).not.toBeNull();
    });

    it('puts the tab in the address, by touch and by the arrows of the keyboard', async () => {
      await render();

      await click($('#tab-cidades'));
      expect(url()).toBe('/admin/servicos?aba=cidades');

      $('#tab-cidades')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
      await settle();
      expect(url()).toBe('/admin/servicos?aba=perguntas');
      expect(document.activeElement?.id).toBe('tab-perguntas');

      $('#tab-perguntas')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'x' }));
      await settle();
      expect(url()).toBe('/admin/servicos?aba=perguntas');
    });

    it('says it is loading, and lets the person try again when the catalog does not come', async () => {
      const first = deferred<AdminCatalog>();
      api.get.mockReturnValueOnce(first.promise);
      await render();
      expect(notice()).toBe('Carregando o catálogo…');

      first.reject(networkFailure());
      await settle();
      expect(alerts()).toEqual([
        'Não foi possível carregar o catálogo agora. Confira a conexão e tente de novo.',
      ]);

      await press('Tentar de novo');
      expect(alerts()).toEqual([]);
      expect($('zf-category-list')).not.toBeNull();
    });
  });

  describe('the list of categories', () => {
    it('shows each one with how many services and professionals it has', async () => {
      await render();

      expect(
        $$('zf-category-list button[aria-expanded]').map((el) => textOf(el).replace(/\s+/g, ' ')),
      ).toEqual([
        'Ar-condicionado3 serviços · sem profissionaisNa Home',
        'Reparos gerais3 serviços · sem profissionaisNa Home',
        'Limpeza3 serviços · sem profissionaisNa Home',
        'Elétrica4 serviços · 1 profissionalNa Home',
        'Hidráulica3 serviços · sem profissionaisNa Home',
        'Pintura2 serviços · 2 profissionaisNa Home',
      ]);
    });

    it('marks with "Na Home" only the first nine that are on', async () => {
      const more = Array.from({ length: 5 }, (_, n) => ({
        ...GARDENING,
        code: `extra-${n}`,
        name: `Extra ${n}`,
        active: n !== 1,
      }));
      api.get.mockResolvedValue({
        ...ADMIN_CATALOG,
        categories: [...ADMIN_CATALOG.categories, ...more],
      });

      await render();

      const marked = $$('zf-category-list button[aria-expanded]')
        .map(textOf)
        .filter((text) => text.includes('Na Home'));
      expect(marked).toHaveLength(9);
      expect(marked.slice(6).map((text) => text.slice(0, 7))).toEqual([
        'Extra 0',
        'Extra 2',
        'Extra 3',
      ]);
    });

    it('opens on the first service on a computer, so there is always a form next to the list', async () => {
      await render();

      expect(url()).toBe('/admin/servicos?servico=air-conditioning-installation');
      expect(formTitle()).toBe('Instalação');
      expect($('zf-category-list button[aria-current="true"]')!.textContent).toContain(
        'Instalação',
      );
    });

    it('opens and closes the services of a category', async () => {
      await render();
      const electrical = (): HTMLElement =>
        $$('zf-category-list button[aria-expanded]').find((el) =>
          textOf(el).startsWith('Elétrica'),
        )!;

      await click(electrical());
      expect(electrical().getAttribute('aria-expanded')).toBe('true');
      expect(textOf($('zf-category-list')!)).toContain('Quadro de energia');

      await click(electrical());
      expect(electrical().getAttribute('aria-expanded')).toBe('false');
      expect(textOf($('zf-category-list')!)).not.toContain('Quadro de energia');
    });

    it('shows a hint instead of a form when the address points to nothing', async () => {
      await render('/admin/servicos?servico=nao-existe');

      expect($('zf-form-heading')).toBeNull();
      expect(textOf($('section[aria-label="Formulário"]')!)).toBe(
        'Escolha um serviço da lista para ver e mudar as perguntas dele.',
      );
    });
  });

  describe('turning on and off', () => {
    it('turns off at once a category that no professional does', async () => {
      const off = withCategory('plumbing', (category) => ({ ...category, active: false }));
      api.setCategoryActive.mockResolvedValue(off);
      await render();

      await flip('Hidráulica');

      expect(api.setCategoryActive).toHaveBeenCalledWith('plumbing', false);
      expect(dialog()).toBeNull();
      expect(isOn('Mostrar Hidráulica para os clientes')).toBe(false);
    });

    it('asks first when professionals do the category, and says nothing is lost', async () => {
      await render();

      await flip('Pintura');
      expect(dialogTitle()).toBe('Desligar Pintura?');
      expect(textOf(dialog()!)).toContain(
        'A categoria some da Home e dos pedidos novos. Os pedidos em andamento continuam, e a escolha dos profissionais fica guardada: é só ligar de novo.',
      );
      await press('Manter ligado');
      expect(dialog()).toBeNull();
      expect(api.setCategoryActive).not.toHaveBeenCalled();

      await flip('Pintura');
      await press('Desligar');
      expect(api.setCategoryActive).toHaveBeenCalledWith('painting', false);
      expect(dialog()).toBeNull();
    });

    it('does not turn on a category with no service on, and says what is missing', async () => {
      api.get.mockResolvedValue(WITH_GARDENING);
      await render();

      await flip('Jardinagem');

      expect(alerts()).toEqual(['Para ligar Jardinagem, ligue antes um serviço dentro dela.']);
      expect(api.setCategoryActive).not.toHaveBeenCalled();
    });

    it('turns a service off at once while the category has another one on', async () => {
      await render();

      await flip('Manutenção');

      expect(api.setServiceActive).toHaveBeenCalledWith('air-conditioning-maintenance', false);
    });

    it('asks first when it is the last service on, because the category goes with it', async () => {
      api.get.mockResolvedValue(
        withCategory('air-conditioning', (category) => ({
          ...category,
          services: category.services.map((service, index) => ({
            ...service,
            active: index === 0,
          })),
        })),
      );
      await render();

      await flip('Instalação');
      expect(dialogTitle()).toBe('Desligar Instalação?');
      expect(textOf(dialog()!)).toContain(
        'É o único serviço ligado em Ar-condicionado. A categoria também some da Home',
      );

      await press('Desligar');
      expect(api.setServiceActive).toHaveBeenCalledWith('air-conditioning-installation', false);
    });

    it('says so, and shows what is still in force, when the server does not answer', async () => {
      api.setCategoryActive.mockRejectedValue(networkFailure());
      await render();

      await flip('Hidráulica');

      expect(alerts()).toEqual([TRY_AGAIN]);
      expect(isOn('Mostrar Hidráulica para os clientes')).toBe(true);
    });

    it('sends one change at a time', async () => {
      const pending = deferred<AdminCatalog>();
      api.setCategoryActive.mockReturnValue(pending.promise);
      await render();

      await flip('Hidráulica');
      await flip('Limpeza');
      pending.resolve(ADMIN_CATALOG);
      await settle();

      expect(api.setCategoryActive).toHaveBeenCalledTimes(1);
    });
  });

  describe('the form of a category', () => {
    it('creates a category, turned off, and keeps it open', async () => {
      api.createCategory.mockResolvedValue(WITH_GARDENING);
      await render();

      await press('+ Nova categoria');
      expect(formTitle()).toBe('Nova categoria');
      expect(textOf($('zf-category-form')!)).not.toContain('Posição na Home');
      await write('Nome da categoria', 'Jardinagem');
      await write('Descrição curta (aparece no cartão da Home)', 'Poda e corte de grama.');
      await click($('input[aria-label="Caminhão"]'));
      await submit();

      expect(api.createCategory).toHaveBeenCalledWith({
        name: 'Jardinagem',
        description: 'Poda e corte de grama.',
        icon: 'truck',
      });
      expect(notice()).toBe('Categoria salva.');
      expect(url()).toBe('/admin/servicos?categoria=jardinagem');
      expect(formTitle()).toBe('Jardinagem');
      expect(textOf($('zf-form-heading')!)).toContain('Desligado');
    });

    it('asks for the name and the description before sending anything', async () => {
      await render('/admin/servicos?novo=categoria');

      await submit();

      expect(alerts()).toEqual([
        'Escreva o nome, com 2 a 60 letras.',
        'Escreva a descrição que vai no cartão da Home.',
      ]);
      expect(field('Nome da categoria').getAttribute('aria-invalid')).toBe('true');
      expect(field('Nome da categoria').getAttribute('aria-describedby')).toContain('name-problem');
      expect(api.createCategory).not.toHaveBeenCalled();

      await write('Nome da categoria', 'Ja');
      expect(alerts()).toEqual([]);
    });

    it('changes a category that exists', async () => {
      await render('/admin/servicos?categoria=painting');
      expect(field('Nome da categoria').value).toBe('Pintura');

      await write('Nome da categoria', 'Pinturas');
      await submit();

      expect(api.updateCategory).toHaveBeenCalledWith('painting', {
        name: 'Pinturas',
        description: 'O cartão de Pintura.',
        icon: 'paint-roller',
      });
    });

    it.each([
      [ProblemCodes.categoryNameTaken, 'Já existe uma categoria com esse nome.'],
      [ProblemCodes.categoryNameInvalid, 'Escreva o nome, com 2 a 60 letras.'],
      [ProblemCodes.categoryDescriptionInvalid, 'Escreva só texto, com até 140 letras.'],
      ['internal.error', TRY_AGAIN],
    ])('explains the refusal %s and keeps what was written', async (code, text) => {
      api.updateCategory.mockRejectedValue(apiFailure(400, code));
      await render('/admin/servicos?categoria=painting');

      await write('Nome da categoria', 'Elétrica');
      await submit();

      expect(alerts()).toEqual([text]);
      expect(field('Nome da categoria').value).toBe('Elétrica');
    });

    it('moves the category on the Home at once, and stops at the ends', async () => {
      await render('/admin/servicos?categoria=air-conditioning');
      expect(textOf($('zf-category-form')!)).toContain('1ª de 6');
      expect(button('Subir')!.getAttribute('aria-disabled')).toBe('true');

      await press('Subir');
      expect(api.moveCategory).not.toHaveBeenCalled();

      await press('Descer');
      expect(api.moveCategory).toHaveBeenCalledWith('air-conditioning', 2);
    });

    it('keeps what is being written when the category moves', async () => {
      await render('/admin/servicos?categoria=air-conditioning');
      await write('Nome da categoria', 'Ar');

      await press('Descer');

      expect(field('Nome da categoria').value).toBe('Ar');
    });
  });

  describe('the form of a service', () => {
    it('shows the questions of the service, in order, and what every request also asks', async () => {
      await render();

      expect(questionRows()).toEqual(['Qual é a potência do aparelho?', 'Quantos aparelhos?']);
      expect(textOf($('zf-service-form')!)).toContain(
        'Uma escolha, obrigatória: 9.000 BTUs, 12.000 BTUs, Não sei',
      );
      expect($$('zf-service-form li').map(textOf)).toEqual([
        'Onde vai ser?',
        'Como é o imóvel?',
        'Descreva o que você precisa',
        'Fotos',
        'Quando?',
      ]);
    });

    it('creates a service with its questions, sent all at once', async () => {
      const pruning = { code: 'jardinagem-poda', name: 'Poda', active: false, questions: [] };
      api.get.mockResolvedValue(WITH_GARDENING);
      api.createService.mockResolvedValue({
        ...ADMIN_CATALOG,
        categories: [...ADMIN_CATALOG.categories, { ...GARDENING, services: [pruning] }],
      });
      await render('/admin/servicos?categoria=jardinagem');

      await press('+ Novo serviço');
      expect(url()).toBe('/admin/servicos?novo=servico&categoria=jardinagem');
      expect(textOf($('zf-service-form')!)).toContain('Nenhuma pergunta própria.');
      await write('Nome do serviço', 'Poda');
      await press('+ Adicionar pergunta');
      await write('Pergunta', 'O que vai podar?');
      await write('Opção 1', 'Árvore');
      await write('Opção 2', 'Cerca viva');
      await submit('zf-question-window');
      expect(api.createService).not.toHaveBeenCalled();
      await submit();

      expect(api.createService).toHaveBeenCalledWith('jardinagem', {
        name: 'Poda',
        questions: [
          {
            text: 'O que vai podar?',
            kind: 'one',
            required: true,
            options: ['Árvore', 'Cerca viva'],
          },
        ],
      });
      expect(notice()).toBe('Serviço salvo.');
      expect(url()).toBe('/admin/servicos?servico=jardinagem-poda');
    });

    it('raises a question one place, and saves the new order with the ids', async () => {
      await render();
      expect(button('Subir: Qual é a potência do aparelho?')).toBeUndefined();

      await press('Subir: Quantos aparelhos?');
      expect(questionRows()).toEqual(['Quantos aparelhos?', 'Qual é a potência do aparelho?']);
      await submit();

      const [code, sent] = api.updateService.mock.calls[0];
      expect(code).toBe('air-conditioning-installation');
      expect(sent.questions.map((question) => question.id)).toEqual(['q-how-many', 'q-power']);
    });

    it('takes a question out only when the service is saved', async () => {
      await render();

      await press('Editar: Quantos aparelhos?');
      await press('Remover pergunta');
      expect(questionRows()).toEqual(['Qual é a potência do aparelho?']);
      expect(api.updateService).not.toHaveBeenCalled();

      await submit();
      expect(api.updateService.mock.calls[0][1].questions).toHaveLength(1);
    });

    it('goes back to what is saved with "Cancelar"', async () => {
      await render();
      await write('Nome do serviço', 'Outro nome');

      await press('Cancelar');

      expect(dialog()).toBeNull();
      expect(field('Nome do serviço').value).toBe('Instalação');
    });

    it('says when the category already has a service with that name', async () => {
      api.updateService.mockRejectedValue(apiFailure(409, ProblemCodes.serviceNameTaken));
      await render();

      await write('Nome do serviço', 'Limpeza');
      await submit();

      expect(alerts()).toEqual(['Já existe um serviço com esse nome nesta categoria.']);
    });

    it('does not send the same form twice', async () => {
      const pending = deferred<AdminCatalog>();
      api.updateService.mockReturnValue(pending.promise);
      await render();

      await submit();
      await submit();
      expect($('zf-service-form button[type="submit"]')!.getAttribute('aria-busy')).toBe('true');
      pending.resolve(ADMIN_CATALOG);
      await settle();

      expect(api.updateService).toHaveBeenCalledTimes(1);
    });

    it('does not offer an eleventh question', async () => {
      const [first] = ADMIN_CATALOG.commonQuestions;
      const ten = Array.from({ length: 10 }, (_, index) => ({ ...first, id: `q${index}` }));
      api.get.mockResolvedValue({
        ...withCategory('air-conditioning', (category) => ({
          ...category,
          services: category.services.map((service) => ({ ...service, questions: ten })),
        })),
        commonQuestions: ten,
      });
      await render();
      expect(button('+ Adicionar pergunta')).toBeUndefined();

      await click($('#tab-perguntas'));
      expect(button('+ Adicionar pergunta')).toBeUndefined();
    });
  });

  describe('the window of a question', () => {
    it('says where the question goes', async () => {
      await render();

      await press('Editar: Quantos aparelhos?');

      expect(dialogTitle()).toBe('Editar pergunta');
      expect(textOf(dialog()!)).toContain('Ar-condicionado · Instalação');
    });

    it('asks for the text and for two different options', async () => {
      await render();
      await press('+ Adicionar pergunta');

      await submit('zf-question-window');
      expect(alerts()).toEqual(['Escreva a pergunta.', 'Escreva pelo menos duas opções.']);

      await write('Pergunta', '???');
      await write('Opção 1', 'Sim');
      await write('Opção 2', ' sim ');
      await submit('zf-question-window');
      expect(alerts()).toEqual(['Escreva a pergunta.', 'Há duas opções iguais.']);
      expect(dialog()).not.toBeNull();
    });

    it('has options only when the answer is a choice, and does not lose them when the kind changes', async () => {
      await render();
      await press('Editar: Qual é a potência do aparelho?');

      await chooseKind('Número');
      expect($('input[aria-label="Opção 1"]')).toBeNull();

      await chooseKind('Várias escolhas');
      expect(field('Opção 1').value).toBe('9.000 BTUs');
    });

    it('sends no options with a number, even if some were written', async () => {
      await render();
      await press('Editar: Qual é a potência do aparelho?');
      await chooseKind('Número');
      await submit('zf-question-window');
      await submit();

      expect(api.updateService.mock.calls[0][1].questions[0]).toMatchObject({
        id: 'q-power',
        kind: 'number',
        options: [],
      });
    });

    it('starts with two empty options when a number becomes a choice', async () => {
      await render();
      await press('Editar: Quantos aparelhos?');

      await chooseKind('Uma escolha');

      expect($$('zf-question-window input[aria-label^="Opção"]')).toHaveLength(2);
      expect(button('Remover a opção 1')).toBeUndefined();
    });

    it('adds options up to twelve, takes one out, and leaves the empty ones behind', async () => {
      await render();
      await press('Editar: Qual é a potência do aparelho?');
      for (let i = 3; i < 12; i++) {
        await press('+ Adicionar opção');
      }
      expect($$('zf-question-window input[aria-label^="Opção"]')).toHaveLength(12);
      expect(button('+ Adicionar opção')).toBeUndefined();

      await press('Remover a opção 1');
      await submit('zf-question-window');

      expect(textOf($('zf-service-form')!)).toContain('Uma escolha, obrigatória: 12.000 BTUs, Não');
    });

    it('makes the answer optional with the switch', async () => {
      await render();
      await press('Editar: Quantos aparelhos?');

      await press('Resposta obrigatória');
      await submit('zf-question-window');

      expect(textOf($('zf-service-form')!)).toContain('Número, opcional');
    });

    it('changes nothing with "Cancelar" and with Esc', async () => {
      await render();

      await press('Editar: Quantos aparelhos?');
      await write('Pergunta', 'Outra coisa?');
      await click(
        [...dialog()!.querySelectorAll('button')].find((el) => textOf(el) === 'Cancelar'),
      );
      expect(dialog()).toBeNull();

      await press('Editar: Quantos aparelhos?');
      dialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await settle();
      expect(dialog()).toBeNull();
      expect(questionRows()[1]).toBe('Quantos aparelhos?');
    });
  });

  describe('the questions of every request', () => {
    const PAGE = '/admin/servicos?aba=perguntas';

    it('shows the fixed ones around the ones of the team, in the order the client sees', async () => {
      await render(PAGE);

      expect($$('zf-common-questions li').map((el) => textOf(el.querySelector('span')!))).toEqual([
        'Onde vai ser?',
        'Como é o imóvel?',
        'Descreva o que você precisa',
        'Fotos',
        'Quando?',
      ]);
      expect($$('zf-common-questions li').map((el) => textOf(el).endsWith('Fixa'))).toEqual([
        true,
        false,
        true,
        true,
        true,
      ]);
    });

    it('saves a new one at once, after the ones that exist', async () => {
      await render(PAGE);

      await press('+ Adicionar pergunta');
      expect(textOf(dialog()!)).toContain('Para todos os serviços');
      await write('Pergunta', 'Tem animal em casa?');
      await chooseKind('Texto curto');
      await submit('zf-question-window');

      expect(api.saveCommonQuestions).toHaveBeenCalledWith([
        ...ADMIN_CATALOG.commonQuestions,
        { text: 'Tem animal em casa?', kind: 'text', required: true, options: [] },
      ]);
      expect(dialog()).toBeNull();
      expect(notice()).toBe('Pergunta salva.');
    });

    it('takes one out at once', async () => {
      await render(PAGE);

      await press('Editar: Como é o imóvel?');
      await press('Remover pergunta');

      expect(api.saveCommonQuestions).toHaveBeenCalledWith([]);
      expect(notice()).toBe('Pergunta removida.');
    });

    it('keeps the window open, with what was written, when it could not save', async () => {
      api.saveCommonQuestions.mockRejectedValue(networkFailure());
      await render(PAGE);

      await press('Editar: Como é o imóvel?');
      await write('Pergunta', 'Que tipo de imóvel é?');
      await submit('zf-question-window');

      expect(alerts()).toEqual([TRY_AGAIN]);
      expect(dialog()!.contains($('[role="alert"]'))).toBe(true);
      expect(field('Pergunta').value).toBe('Que tipo de imóvel é?');
    });
  });

  describe('the cities', () => {
    const PAGE = '/admin/servicos?aba=cidades';
    const search = async (term: string): Promise<void> => {
      await write('Procure a cidade', term);
      await new Promise((resolve) => setTimeout(resolve, SEARCH_WAIT_MS + 20));
      await settle();
    };

    it('shows each one with its state, how many professionals it has and if it is on', async () => {
      await render(PAGE);

      const rows = $$('zf-city-list li').map(textOf);
      expect(rows).toHaveLength(6);
      expect(rows[0]).toBe('Blumenau, SC2 profissionaisLigada');
      expect(rows[1]).toBe('Florianópolis, SCSem profissionaisLigada');
    });

    it('turns off at once a city with no professional, and asks first when there are some', async () => {
      await render(PAGE);

      await press('Atender em Itapema');
      expect(api.setCityActive).toHaveBeenCalledWith('itapema', false);

      await press('Atender em Blumenau');
      expect(dialogTitle()).toBe('Desligar Blumenau, SC?');
      expect(textOf(dialog()!)).toContain('Novos pedidos dessa cidade vão para a lista de espera.');
      await press('Desligar');
      expect(api.setCityActive).toHaveBeenLastCalledWith('blumenau', false);
    });

    describe('with people on the waiting list', () => {
      const withWaiting = (waiting: number): AdminCatalog => ({
        ...ADMIN_CATALOG,
        cities: ADMIN_CATALOG.cities.map((city) =>
          city.code === 'itapema' ? { ...city, active: false, waiting } : city,
        ),
      });

      it('says how many are waiting only while the city is off', async () => {
        api.get.mockResolvedValue(withWaiting(3));
        await render(PAGE);

        expect($$('zf-city-list li').map(textOf)[3]).toBe(
          'Itapema, SCSem profissionais · 3 pessoas na lista de esperaDesligada',
        );
        expect(textOf($('zf-city-list')!).match(/lista de esperaDesligada/g)).toHaveLength(1);
      });

      it.each([
        [3, '3 pessoas estão na lista de espera. Cada uma recebe um SMS, uma vez só.'],
        [1, '1 pessoa está na lista de espera. Ela recebe um SMS, uma vez só.'],
      ])('shows the text message before turning it on (%i)', async (waiting, text) => {
        api.get.mockResolvedValue(withWaiting(waiting));
        await render(PAGE);

        await press('Atender em Itapema');
        expect(api.setCityActive).not.toHaveBeenCalled();
        expect(dialogTitle()).toBe('Ligar Itapema?');
        expect(textOf(dialog()!)).toContain(text);
        expect(textOf(dialog()!)).toContain('Zelafy: chegamos a Itapema!');

        await press('Cancelar');
        expect(dialog()).toBeNull();
        expect(api.setCityActive).not.toHaveBeenCalled();

        await press('Atender em Itapema');
        await press('Ligar e avisar');
        expect(api.setCityActive).toHaveBeenCalledWith('itapema', true);
        expect(dialog()).toBeNull();
      });

      it('turns it on at once when nobody is waiting', async () => {
        api.get.mockResolvedValue(withWaiting(0));
        await render(PAGE);
        expect(textOf($('zf-city-list')!)).toContain('ninguém na lista de espera');

        await press('Atender em Itapema');

        expect(dialog()).toBeNull();
        expect(api.setCityActive).toHaveBeenCalledWith('itapema', true);
      });
    });

    it('finds a city in the official list and adds it, turned off', async () => {
      await render(PAGE);

      await press('+ Nova cidade');
      expect(document.activeElement).toBe(field('Procure a cidade'));
      await search(' timbo ');
      expect(api.searchMunicipalities).toHaveBeenCalledWith('timbo');
      await press('Timbó, SC Adicionar');

      expect(api.addCity).toHaveBeenCalledWith(4218202);
      expect(dialog()).toBeNull();
      expect(notice()).toBe('Timbó, SC está na lista, desligada.');
    });

    it('waits for the second letter, and for the person to stop typing', async () => {
      await render(PAGE);
      await press('+ Nova cidade');

      await search('t');
      await write('Procure a cidade', 'ti');
      await search('tim');

      expect(api.searchMunicipalities.mock.calls).toEqual([['tim']]);
    });

    it('shows only the answer of the last search', async () => {
      const slow = deferred<readonly Municipality[]>();
      api.searchMunicipalities.mockReturnValueOnce(slow.promise);
      await render(PAGE);
      await press('+ Nova cidade');

      await search('ga');
      await search('tim');
      slow.resolve([{ ibgeCode: 1, name: 'Gaspar', state: 'SC' }]);
      await settle();

      expect($$('zf-city-window li').map(textOf)).toEqual(['Timbó, SC Adicionar']);
    });

    it('says when no city has the name, and when it could not search', async () => {
      api.searchMunicipalities.mockResolvedValueOnce([]);
      await render(PAGE);
      await press('+ Nova cidade');
      await search('xyz');
      expect(textOf($('#city-status')!)).toBe('Nenhuma cidade fora da sua lista tem esse nome.');

      api.searchMunicipalities.mockRejectedValueOnce(networkFailure());
      await search('timb');
      expect(alerts()).toEqual(['Não deu para procurar agora. Confira a conexão e tente de novo.']);
    });

    it('reads the list again when someone else had already added the city', async () => {
      api.addCity.mockRejectedValue(apiFailure(409, ProblemCodes.cityAlreadyAdded));
      await render(PAGE);
      await press('+ Nova cidade');
      await search('timbo');

      await press('Timbó, SC Adicionar');

      expect(api.get).toHaveBeenCalledTimes(2);
      expect(dialog()).toBeNull();
    });

    it('keeps the window open when the city could not be added, and closes with "Fechar"', async () => {
      api.addCity.mockRejectedValue(networkFailure());
      await render(PAGE);
      await press('+ Nova cidade');
      await search('timbo');

      await press('Timbó, SC Adicionar');
      expect(alerts()).toEqual([TRY_AGAIN]);

      await press('Fechar');
      expect(dialog()).toBeNull();
    });
  });

  describe('leaving with something not saved', () => {
    it('asks before opening something else, and stays when the person wants to go on', async () => {
      await render();
      await write('Nome do serviço', 'Outro nome');

      await press('+ Nova categoria');
      expect(dialogTitle()).toBe('Descartar o que você mudou?');
      await press('Continuar editando');

      expect(url()).toBe('/admin/servicos?servico=air-conditioning-installation');
      expect(field('Nome do serviço').value).toBe('Outro nome');
    });

    it('goes on, without what was written, when the person discards it', async () => {
      await render();
      await write('Nome do serviço', 'Outro nome');

      await press('+ Nova categoria');
      await press('Descartar');

      expect(url()).toBe('/admin/servicos?novo=categoria');
      expect(dialog()).toBeNull();
    });

    it('asks before going to another page too', async () => {
      await render();
      await write('Nome do serviço', 'Outro nome');

      const leaving = TestBed.inject(Router).navigateByUrl('/admin');
      // A navegação espera a resposta, e com ela pendente o `whenStable` do `settle` não terminaria.
      await new Promise((resolve) => setTimeout(resolve, 0));
      harness.detectChanges();
      button('Descartar')!.click();

      await expect(leaving).resolves.toBe(true);
      expect(url()).toBe('/admin');
    });

    it('does not ask when what was written is the same as what is saved', async () => {
      await render();
      await write('Nome do serviço', 'Outro nome');
      await write('Nome do serviço', 'Instalação');

      await press('+ Nova categoria');

      expect(dialog()).toBeNull();
      expect(url()).toBe('/admin/servicos?novo=categoria');
    });
  });

  describe('on the phone', () => {
    it('opens on the list alone, with the way back to the Verificação and "Mais" marked', async () => {
      await render('/admin/servicos', false);

      expect(url()).toBe('/admin/servicos');
      expect($('zf-form-heading')).toBeNull();
      expect($('a[aria-label="Voltar para a Verificação"]')!.getAttribute('href')).toBe('/admin');
      expect(textOf($('nav[aria-label="Navegação do painel"] a[aria-current="page"]')!)).toBe(
        'Mais',
      );
    });

    it('shows the form in place of the list, and goes back to it with the arrow', async () => {
      await render('/admin/servicos?servico=air-conditioning-installation', false);
      expect($('zf-category-list')).toBeNull();
      expect(formTitle()).toBe('Instalação');

      await press('Voltar para a lista');

      expect(url()).toBe('/admin/servicos');
      expect($('zf-category-list')).not.toBeNull();
    });

    it('asks before going back with something not saved', async () => {
      await render('/admin/servicos?servico=air-conditioning-installation', false);
      await write('Nome do serviço', 'Outro nome');

      await press('Voltar para a lista');
      expect(dialogTitle()).toBe('Descartar o que você mudou?');
      await press('Descartar');

      expect($('zf-category-list')).not.toBeNull();
    });

    it('goes back to the list after saving, with the notice', async () => {
      await render('/admin/servicos?categoria=painting', false);

      await write('Nome da categoria', 'Pinturas');
      await submit();

      expect(url()).toBe('/admin/servicos');
      expect(notice()).toBe('Categoria salva.');
      expect($('zf-category-list')).not.toBeNull();
    });
  });
});
