import { jest } from '@jest/globals';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { USER, apiFailure } from '../../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore } from '../../../../testing/auth-store-fake';
import { ADMIN_CATALOG, servicesOf } from '../../../../testing/catalog-fakes';
import { fakeCountdownClock } from '../../../../testing/login-harness';
import { installMatchMedia, MatchMediaController } from '../../../../testing/match-media';
import { DocumentType } from '../../atender/professional-profile.models';
import { AdminCatalogApi } from '../catalog/admin-catalog.api';
import { AdminVerificationApi } from './verification.api';
import { ADJUSTMENT_SHORTCUTS } from './verification-desk';
import { VerificationPage } from './verification-page';
import { QueueItem, VerificationCase, VerificationQueue } from './verification.models';

const NOW = new Date('2026-12-17T15:00:00Z');
const ID_CARLOS = '11111111-1111-4111-8111-111111111111';
const ID_LUCIANO = '22222222-2222-4222-8222-222222222222';
const ID_THIAGO = '33333333-3333-4333-8333-333333333333';
const TYPES: readonly DocumentType[] = ['id-front', 'id-back', 'selfie', 'proof-of-address'];

const ITEMS: Record<string, QueueItem> = {
  [ID_CARLOS]: {
    userId: ID_CARLOS,
    shortName: 'Carlos D.',
    services: ['plumbing-leaks', 'plumbing-unclogging'],
    cities: ['blumenau', 'itajai'],
    submittedAt: '2026-12-15T14:08:00Z',
    reviewedAt: null,
    photoId: null,
  },
  [ID_LUCIANO]: {
    userId: ID_LUCIANO,
    shortName: 'Luciano C.',
    services: servicesOf('air-conditioning'),
    cities: ['blumenau'],
    submittedAt: '2026-12-16T13:00:00Z',
    reviewedAt: null,
    photoId: null,
  },
  [ID_THIAGO]: {
    userId: ID_THIAGO,
    shortName: 'Thiago A.',
    services: ['cleaning-home', 'electrical-shower'],
    cities: ['joinville'],
    submittedAt: '2026-12-17T10:00:00Z',
    reviewedAt: null,
    photoId: null,
  },
};

const queue = (...ids: string[]): VerificationQueue => ({
  counts: { inReview: ids.length, approved: 18, needsAdjustment: 2 },
  items: ids.map((id) => ITEMS[id]),
});

const caseOf = (id: string, extra: Partial<VerificationCase> = {}): VerificationCase => ({
  userId: id,
  status: 'in-review',
  fullName: 'Carlos Dias Martins',
  shortName: ITEMS[id].shortName,
  maskedPhone: '(47) 9****-3318',
  services: ITEMS[id].services,
  cities: ITEMS[id].cities,
  about: 'Trabalho há 12 anos com instalações e reparos hidráulicos.',
  note: '',
  submittedAt: ITEMS[id].submittedAt,
  reviewedAt: null,
  reviewedBy: null,
  photoId: null,
  documents: TYPES.map((type, index) => ({
    type,
    fileName: `IMG_204${index + 1}.jpg`,
    sizeBytes: 2.4 * 1024 * 1024,
    contentType: 'image/jpeg',
    uploadedAt: '2026-12-15T14:00:00Z',
  })),
  ...extra,
});

/**
 * O texto como a pessoa o ouve: cada pedaço de texto separado do seguinte por um espaço (o `textContent` cola os
 * elementos vizinhos, que na tela são blocos e o leitor de tela lê um de cada vez).
 */
const failing = <T>(reason: unknown): Promise<T> =>
  jest.fn<() => Promise<T>>().mockRejectedValue(reason)();

const textOf = (element: Element): string => {
  const parts: string[] = [];
  const walk = (node: Node): void => {
    if (node.nodeType === Node.TEXT_NODE) {
      const text = (node.textContent ?? '').trim();
      if (text) {
        parts.push(text);
      }
    } else {
      node.childNodes.forEach(walk);
    }
  };
  walk(element);
  return parts.join(' ').replace(/\s+/g, ' ').trim();
};

@Component({ template: 'em breve' })
class Soon {}

describe('VerificationPage', () => {
  let api: {
    [K in keyof AdminVerificationApi]: jest.Mock<AdminVerificationApi[K]>;
  };
  let getCatalog: jest.Mock<AdminCatalogApi['get']>;
  let auth: AuthStoreFake;
  let objectUrls: jest.Mock<() => string>;
  let released: jest.Mock<(url: string) => void>;
  let media: MatchMediaController;
  let harness: RouterTestingHarness;
  let page: HTMLElement;

  const settle = async (): Promise<void> => {
    for (let i = 0; i < 4; i++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      harness.detectChanges();
    }
    await harness.fixture.whenStable();
  };

  const render = async (url = '/admin', wide = true): Promise<void> => {
    media = installMatchMedia(false, wide);
    auth = fakeAuthStore('authenticated', { ...USER, name: 'Aurel Teixeira', roles: ['admin'] });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'admin', component: VerificationPage },
          { path: 'em-breve', component: Soon },
          { path: 'perfil', component: Soon },
        ]),
        auth.provider,
        { provide: AdminVerificationApi, useValue: api },
        { provide: AdminCatalogApi, useValue: { get: getCatalog } },
      ],
    });
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    page = harness.routeNativeElement!;
    document.body.appendChild(page);
    await settle();
  };

  const $ = (selector: string): HTMLElement | null => document.body.querySelector(selector);
  const $$ = (selector: string, root: ParentNode = document.body): HTMLElement[] => [
    ...root.querySelectorAll<HTMLElement>(selector),
  ];
  const byText = (selector: string, text: string): HTMLElement | null =>
    $$(selector).find((el) => textOf(el) === text) ?? null;
  const click = async (element: Element | null): Promise<void> => {
    expect(element).not.toBeNull();
    (element as HTMLElement).click();
    await settle();
  };
  const url = (): string => TestBed.inject(Router).url;
  const detail = (): HTMLElement => $('section[aria-label="Cadastro selecionado"]')!;
  const zoom = (): HTMLElement | null => $('zf-photo-zoom [role="dialog"]');
  const checks = (): HTMLInputElement[] => $$('input[type="checkbox"]') as HTMLInputElement[];
  const noteField = (): HTMLTextAreaElement => $('#adjust-note') as HTMLTextAreaElement;

  beforeEach(() => {
    fakeCountdownClock();
    jest.setSystemTime(NOW);
    getCatalog = jest.fn<AdminCatalogApi['get']>().mockResolvedValue(ADMIN_CATALOG);
    api = {
      list: jest
        .fn<AdminVerificationApi['list']>()
        .mockResolvedValue(queue(ID_CARLOS, ID_LUCIANO, ID_THIAGO)),
      get: jest
        .fn<AdminVerificationApi['get']>()
        .mockImplementation((id) => Promise.resolve(caseOf(id))),
      document: jest
        .fn<AdminVerificationApi['document']>()
        .mockImplementation(() => Promise.resolve(new Blob(['x'], { type: 'image/jpeg' }))),
      approve: jest.fn<AdminVerificationApi['approve']>().mockResolvedValue(undefined),
      requestAdjustment: jest
        .fn<AdminVerificationApi['requestAdjustment']>()
        .mockResolvedValue(undefined),
      personPhoto: jest
        .fn<AdminVerificationApi['personPhoto']>()
        .mockImplementation((id) => Promise.resolve(new Blob([id], { type: 'image/jpeg' }))),
      takeDownPhoto: jest.fn<AdminVerificationApi['takeDownPhoto']>().mockResolvedValue(undefined),
    };
    let n = 0;
    objectUrls = jest.fn(() => `blob:photo-${++n}`);
    released = jest.fn();
    URL.createObjectURL = objectUrls;
    URL.revokeObjectURL = released;
  });

  afterEach(() => {
    jest.useRealTimers();
    page.remove();
  });

  describe('on a computer', () => {
    it('has the title, the "Administração" badge and the initials of the person in the circle', async () => {
      await render();

      expect(textOf($('h1')!)).toBe('Verificação de profissionais');
      expect(textOf($('main')!)).toContain('Painel administrativo');
      const who = $$('zf-admin-who').find((el) => !el.closest('header'))!;
      expect(textOf(who)).toBe('Administração AT');
      expect(who.querySelector('span')?.classList.contains('bg-accent')).toBe(true);
      expect(who.querySelector('a')?.getAttribute('href')).toBe('/perfil');
    });

    it('has the three tabs with the numbers of the API, the queue first', async () => {
      await render();

      const tabs = $$('[role="tab"]');
      expect(tabs.map(textOf)).toEqual(['Na fila (3)', 'Verificados (18)', 'Com ajuste (2)']);
      expect(tabs.map((tab) => tab.getAttribute('aria-selected'))).toEqual([
        'true',
        'false',
        'false',
      ]);
      expect($('[role="tablist"]')?.getAttribute('aria-label')).toBe('Estado dos cadastros');
      expect(api.list).toHaveBeenCalledWith('in-review');
    });

    it('lists the queue, oldest first, with the time waiting and the chip of each one', async () => {
      await render();

      const cards = $$('zf-queue-list a');
      expect(cards.map((card) => textOf(card))).toEqual([
        'CD Carlos D. Mais de 24 h Hidráulica Enviado há 2 dias',
        'LC Luciano C. Mais de 24 h Ar-condicionado Enviado ontem',
        'TA Thiago A. Aguardando Limpeza · Elétrica Enviado há 5 h',
      ]);
    });

    it('opens the first case by itself and marks it in the list', async () => {
      await render();

      expect(url()).toBe(`/admin?cadastro=${ID_CARLOS}`);
      const cards = $$('zf-queue-list a');
      expect(cards[0].getAttribute('aria-current')).toBe('true');
      expect(cards[0].className).toContain('border-2');
      expect(cards[1].getAttribute('aria-current')).toBeNull();
      expect(textOf(detail().querySelector('h2')!)).toBe('Carlos D.');
    });

    it('shows who sent it and when, the status chip and the sections of the approved board', async () => {
      await render();

      const text = textOf(detail());
      expect(text).toContain('Cadastro enviado há 2 dias 15/12/2026 às 11:08');
      expect(text).toContain('Aguardando');
      expect([...detail().querySelectorAll('zf-case-view section h2')].map(textOf)).toEqual([
        'Dados',
        'Documentos',
        'Conferência',
      ]);
    });

    it('shows the data with the phone masked by dots, the names of the cities and the services', async () => {
      await render();

      const text = textOf(detail());
      expect(text).toContain('Nome completo Carlos Dias Martins');
      expect(text).toContain('Celular (47) 9••••-3318');
      expect(text).not.toContain('*');
      expect(text).toContain('Atende em Blumenau · Itajaí');
      expect(text).toContain('Serviços Hidráulica: Vazamentos e Desentupimentos');
      expect(text).toContain(
        'Sobre (aparece no perfil público) Trabalho há 12 anos com instalações e reparos hidráulicos.',
      );
    });

    it('shows the codes, and still works, when the catalog did not come', async () => {
      getCatalog.mockRejectedValue(apiFailure(500, 'internal.error'));
      await render();

      expect(textOf(detail())).toContain('Serviços plumbing-leaks · plumbing-unclogging');
      expect(textOf(detail())).toContain('Atende em blumenau · itajai');
    });

    it('says the person wrote nothing about themselves when the field is empty', async () => {
      api.get.mockImplementation((id) => Promise.resolve(caseOf(id, { about: '' })));
      await render();

      expect(textOf(detail())).toContain('Sobre (aparece no perfil público) Não escreveu nada.');
    });

    it('has the four documents, with the file and the size, and each photo as an image', async () => {
      await render();

      const tiles = $$('zf-document-tile');
      expect(tiles.map((tile) => textOf(tile.querySelector('span')!))).toEqual([
        'Frente do documento com foto',
        'Verso do documento',
        'Selfie segurando o documento',
        'Comprovante de residência',
      ]);
      expect(textOf(tiles[0])).toContain('IMG_2041.jpg · 2,4 MB');
      expect(tiles.map((tile) => tile.querySelector('img')?.getAttribute('src'))).toEqual([
        'blob:photo-1',
        'blob:photo-2',
        'blob:photo-3',
        'blob:photo-4',
      ]);
      expect(tiles[0].querySelector('img')?.getAttribute('alt')).toBe('');
    });

    it('opens the zoom window with "Ampliar", from the button and from the picture', async () => {
      await render();

      await click(byText('zf-document-tile button', 'Ampliar'));
      expect(textOf(zoom()!.querySelector('h2')!)).toBe('Frente do documento com foto');
      expect(textOf(zoom()!)).toContain('1 de 4 · IMG_2041.jpg · 2,4 MB');
      expect(zoom()!.querySelector('[data-stage] img')?.getAttribute('src')).toBe('blob:photo-1');

      await click(zoom()!.querySelector('button[aria-label="Fechar"]'));
      expect(zoom()).toBeNull();

      await click($('zf-document-tile button[aria-label="Ampliar: Verso do documento"]'));
      expect(zoom()!.querySelector('[data-stage] img')?.getAttribute('src')).toBe('blob:photo-2');
      expect(api.document).toHaveBeenCalledTimes(4);
    });

    it('goes through the four documents without closing the window', async () => {
      await render();
      await click(byText('zf-document-tile button', 'Ampliar'));

      await click(zoom()!.querySelector('button[aria-label="Próxima foto"]'));
      expect(textOf(zoom()!)).toContain('2 de 4 · IMG_2042.jpg');

      await click(zoom()!.querySelector('button[aria-label="Ver: Comprovante de residência"]'));
      expect(textOf(zoom()!)).toContain('4 de 4 · IMG_2044.jpg');
    });

    it('loads a photo that failed from inside the window', async () => {
      api.document.mockImplementation((_id, type) =>
        type === 'id-back'
          ? failing(apiFailure(500, 'http.500'))
          : Promise.resolve(new Blob(['x'])),
      );
      await render();
      await click(byText('zf-document-tile button', 'Ampliar'));
      await click(zoom()!.querySelector('button[aria-label="Próxima foto"]'));
      expect(zoom()!.querySelector('[data-stage]')).toBeNull();

      api.document.mockImplementation(() => Promise.resolve(new Blob(['y'])));
      await click(byText('zf-photo-zoom button', 'Não carregou. Tentar de novo'));

      expect(api.document).toHaveBeenLastCalledWith(ID_CARLOS, 'id-back');
      expect(zoom()!.querySelector('[data-stage] img')).not.toBeNull();
    });

    it('lists in the window only the documents that were sent', async () => {
      api.get.mockImplementation((id) =>
        Promise.resolve(caseOf(id, { documents: caseOf(id).documents.slice(0, 2) })),
      );
      await render();
      await click(byText('zf-document-tile button', 'Ampliar'));

      expect(textOf(zoom()!)).toContain('1 de 2');
      expect(zoom()!.querySelectorAll('[aria-label="Documentos"] button')).toHaveLength(2);
    });

    it('shows an icon and "Carregando a foto…" while the photo comes, and does not open it yet', async () => {
      api.document.mockImplementation(() => new Promise<Blob>(() => undefined));
      await render();

      const tile = $('zf-document-tile')!;
      expect(tile.querySelector('img')).toBeNull();
      expect(tile.querySelector('svg')).not.toBeNull();
      expect(textOf(tile)).toContain('Carregando a foto…');
      const picture = tile.querySelector('button')!;
      expect(picture.getAttribute('aria-disabled')).toBe('true');
      await click(picture);
      expect(zoom()).toBeNull();
    });

    it('says a photo did not load and loads it again on demand', async () => {
      api.document.mockImplementation((_id, type) =>
        type === 'selfie' ? failing(apiFailure(500, 'http.500')) : Promise.resolve(new Blob(['x'])),
      );
      await render();
      const retry = byText('zf-document-tile button', 'Não carregou. Tentar de novo');
      expect(retry).not.toBeNull();
      expect($$('zf-document-tile img')).toHaveLength(3);

      api.document.mockImplementation(() => Promise.resolve(new Blob(['y'])));
      await click(retry);

      expect($$('zf-document-tile img')).toHaveLength(4);
      expect(byText('zf-document-tile button', 'Não carregou. Tentar de novo')).toBeNull();
    });

    it('has the four items of the conference, none marked, and "0 de 4 marcados"', async () => {
      await render();

      const labels = $$('label').filter((l) => l.querySelector('input[type="checkbox"]'));
      expect(labels.map(textOf)).toEqual([
        'O nome do documento confere com o do cadastro',
        'Frente e verso estão legíveis e dentro da validade',
        'O rosto da selfie é o do documento, e o documento aparece junto',
        'O comprovante é recente e está no nome da pessoa',
      ]);
      expect(checks().every((box) => !box.checked)).toBe(true);
      expect(textOf(detail())).toContain('0 de 4 marcados');
    });

    it('keeps "Aprovar cadastro" off, with the help text, until the four items are marked', async () => {
      await render();
      const approve = byText('button', 'Aprovar cadastro')!;
      expect(approve.getAttribute('aria-disabled')).toBe('true');
      expect(textOf(detail())).toContain(
        'Marque os 4 itens da conferência para poder aprovar. Para pedir ajuste não precisa marcar nada.',
      );
      expect(approve.getAttribute('aria-describedby')).toBe('approve-help');

      await click(approve);
      expect($('[role="dialog"]')).toBeNull();

      for (const box of checks().slice(0, 3)) {
        await click(box);
      }
      expect(textOf(detail())).toContain('3 de 4 marcados');
      expect(byText('button', 'Aprovar cadastro')!.getAttribute('aria-disabled')).toBe('true');

      await click(checks()[3]);
      expect(textOf(detail())).toContain('4 de 4 marcados');
      expect(byText('button', 'Aprovar cadastro')!.getAttribute('aria-disabled')).toBeNull();
      expect($('#approve-help')).toBeNull();
    });

    it('has the note about the record under the buttons', async () => {
      await render();

      expect(textOf(detail())).toContain(
        'A decisão fica registrada com data e responsável. O celular aparece mascarado e os documentos só são abertos por quem confere o cadastro.',
      );
    });

    it('opens the confirmation with the words of the board, and "Voltar" closes it without approving', async () => {
      await render();
      for (const box of checks()) {
        await click(box);
      }

      await click(byText('button', 'Aprovar cadastro'));

      const dialog = $('[role="dialog"]')!;
      expect(dialog.getAttribute('aria-modal')).toBe('true');
      expect(dialog.getAttribute('aria-labelledby')).toBe('confirm-title');
      expect(textOf($('#confirm-title')!)).toBe('Aprovar o cadastro de Carlos D.?');
      expect(textOf(dialog)).toContain(
        'O perfil passa a aparecer na busca para os clientes. Depois de aprovar, esta decisão não pode ser desfeita por aqui.',
      );
      expect(textOf(dialog)).toContain('Conferência completa: 4 de 4 itens marcados');

      await click(byText('[role="dialog"] button', 'Voltar'));
      expect($('[role="dialog"]')).toBeNull();
      expect(api.approve).not.toHaveBeenCalled();
    });

    it('approves, warns and opens the next case in the queue', async () => {
      await render();
      for (const box of checks()) {
        await click(box);
      }
      await click(byText('button', 'Aprovar cadastro'));
      api.list.mockResolvedValue({
        ...queue(ID_LUCIANO, ID_THIAGO),
        counts: { inReview: 2, approved: 19, needsAdjustment: 2 },
      });

      await click(byText('[role="dialog"] button', 'Aprovar cadastro'));

      expect(api.approve).toHaveBeenCalledWith(ID_CARLOS);
      expect($('[role="dialog"]')).toBeNull();
      expect(textOf($('main [role="status"]')!)).toBe(
        'Cadastro de Carlos D. aprovado. A pessoa vai receber um aviso por SMS.',
      );
      expect($$('[role="tab"]').map(textOf)).toEqual([
        'Na fila (2)',
        'Verificados (19)',
        'Com ajuste (2)',
      ]);
      expect(url()).toBe(`/admin?cadastro=${ID_LUCIANO}`);
      expect(textOf(detail().querySelector('h2')!)).toBe('Luciano C.');
      expect(checks().every((box) => !box.checked)).toBe(true);
    });

    it('tells that another person decided first, and keeps the screen up to date', async () => {
      await render();
      for (const box of checks()) {
        await click(box);
      }
      await click(byText('button', 'Aprovar cadastro'));
      api.approve.mockRejectedValue(apiFailure(409, 'marketplace.verification.not_in_review'));
      api.get.mockImplementation((id) =>
        Promise.resolve(
          caseOf(id, {
            status: 'approved',
            reviewedAt: '2026-12-17T14:00:00Z',
            reviewedBy: 'Marta P.',
          }),
        ),
      );

      await click(byText('[role="dialog"] button', 'Aprovar cadastro'));

      expect($('[role="dialog"]')).toBeNull();
      expect(textOf($('main [role="status"]')!)).toBe(
        'Este cadastro já foi decidido por outra pessoa da equipe. A tela foi atualizada.',
      );
      expect(textOf(detail())).toContain('Cadastro aprovado');
      expect($$('label input[type="checkbox"]')).toHaveLength(0);
    });

    it('says inside the window that the Admin cannot decide their own profile', async () => {
      await render();
      for (const box of checks()) {
        await click(box);
      }
      await click(byText('button', 'Aprovar cadastro'));
      api.approve.mockRejectedValue(apiFailure(403, 'marketplace.verification.own_profile'));

      await click(byText('[role="dialog"] button', 'Aprovar cadastro'));

      expect(textOf($('[role="dialog"] [role="alert"]')!)).toBe(
        'Você não pode decidir sobre o seu próprio cadastro.',
      );
    });

    it('opens "Pedir ajuste" inside the case, in the place of the buttons, with no item marked', async () => {
      await render();

      await click(byText('button', 'Pedir ajuste'));

      expect($('[role="dialog"]')).toBeNull();
      const panel = $('section[aria-label="Pedir ajuste"]')!;
      expect(textOf(panel.querySelector('h2')!)).toBe('Pedir ajuste');
      expect(textOf(panel)).toContain(
        'A pessoa lê este motivo no Perfil e envia as fotos de novo. Diga qual foto precisa mudar e por quê.',
      );
      expect($$('button', panel).length).toBeGreaterThan(0);
      expect(byText('button', 'Aprovar cadastro')).toBeNull();
      expect(textOf(panel)).toContain('0 de 300');
      expect(document.activeElement?.id).toBe('adjust-note');
    });

    it('has the four shortcuts of the board, and each one writes its sentence in the reason', async () => {
      await render();
      await click(byText('button', 'Pedir ajuste'));

      const chips = $$('[aria-label="Motivos comuns"] button');
      expect(chips.map(textOf)).toEqual(ADJUSTMENT_SHORTCUTS.map((s) => s.label));
      await click(chips[0]);
      const field = noteField();
      expect(field.value).toBe(ADJUSTMENT_SHORTCUTS[0].text);
      expect(textOf($('#adjust-count')!)).toBe(`${ADJUSTMENT_SHORTCUTS[0].text.length} de 300`);
    });

    it('counts what is typed and limits the reason to 300 characters', async () => {
      await render();
      await click(byText('button', 'Pedir ajuste'));
      const field = noteField();

      field.value = 'A selfie ficou escura.';
      field.dispatchEvent(new Event('input'));
      await settle();

      expect(textOf($('#adjust-count')!)).toBe('22 de 300');
      expect(field.getAttribute('maxlength')).toBe('300');
    });

    it('asks for the reason when it is empty, and ties the message to the field', async () => {
      await render();
      await click(byText('button', 'Pedir ajuste'));

      await click(byText('button', 'Enviar pedido de ajuste'));

      expect(textOf($('#adjust-error')!)).toBe('Escreva o motivo do ajuste.');
      expect($('#adjust-note')?.getAttribute('aria-invalid')).toBe('true');
      expect($('#adjust-note')?.getAttribute('aria-describedby')).toBe('adjust-error adjust-count');
      expect(api.requestAdjustment).not.toHaveBeenCalled();
    });

    it('sends the adjustment with the reason, warns, and opens the next case', async () => {
      await render();
      await click(byText('button', 'Pedir ajuste'));
      const field = noteField();
      field.value = 'A selfie ficou escura.';
      field.dispatchEvent(new Event('input'));
      await settle();
      api.list.mockResolvedValue(queue(ID_LUCIANO, ID_THIAGO));

      await click(byText('button', 'Enviar pedido de ajuste'));

      expect(api.requestAdjustment).toHaveBeenCalledWith(ID_CARLOS, 'A selfie ficou escura.');
      expect(textOf($('main [role="status"]')!)).toBe(
        'Pedido de ajuste enviado para Carlos D. A pessoa vai receber um aviso por SMS.',
      );
      expect(textOf(detail().querySelector('h2')!)).toBe('Luciano C.');
    });

    it('closes the reason with Cancelar and brings the buttons back', async () => {
      await render();
      await click(byText('button', 'Pedir ajuste'));

      await click(byText('button', 'Cancelar'));

      expect($('section[aria-label="Pedir ajuste"]')).toBeNull();
      expect(byText('button', 'Aprovar cadastro')).not.toBeNull();
    });

    it('does not paint the reason field blue when it has the focus', async () => {
      await render();
      await click(byText('button', 'Pedir ajuste'));
      const field = noteField();

      expect(field.className).not.toMatch(/focus|ring|outline|border-link|border-brand/);
      expect(field.className).toContain('border-field-line');
    });

    it('opens another case from the list, keeping the tab', async () => {
      await render();

      await click($$('zf-queue-list a')[2]);

      expect(url()).toBe(`/admin?cadastro=${ID_THIAGO}`);
      expect(textOf(detail().querySelector('h2')!)).toBe('Thiago A.');
      expect($$('zf-queue-list a')[2].getAttribute('aria-current')).toBe('true');
    });

    it('moves to the "Verificados" tab: the list of approved cases, with the banner of the decision', async () => {
      const approved: VerificationQueue = {
        counts: { inReview: 3, approved: 18, needsAdjustment: 2 },
        items: [
          {
            ...ITEMS[ID_CARLOS],
            submittedAt: '2026-12-13T09:12:00Z',
            reviewedAt: '2026-12-16T13:00:00Z',
          },
        ],
      };
      api.list.mockImplementation((status) =>
        Promise.resolve(status === 'approved' ? approved : queue(ID_CARLOS, ID_LUCIANO, ID_THIAGO)),
      );
      api.get.mockImplementation((id) =>
        Promise.resolve(
          caseOf(id, {
            status: 'approved',
            reviewedAt: '2026-12-16T20:02:00Z',
            reviewedBy: 'Aurel T.',
          }),
        ),
      );
      await render();

      await click(byText('[role="tab"]', 'Verificados (18)'));

      expect(url()).toBe(`/admin?aba=verificados&cadastro=${ID_CARLOS}`);
      expect(textOf($$('zf-queue-list a')[0])).toBe(
        'CD Carlos D. Verificado Hidráulica Aprovado ontem',
      );
      const text = textOf(detail());
      expect(text).toContain('Cadastro aprovado');
      expect(text).toContain(
        'Decisão registrada em 16/12/2026 às 17:02, por Aurel T. O perfil aparece na busca para os clientes.',
      );
      expect(text).toContain('Verificado');
      expect(detail().querySelector('zf-status-chip')?.classList.contains('bg-verified')).toBe(
        true,
      );
      expect(textOf(detail().querySelector('div.bg-verified')!)).toContain('Cadastro aprovado');
      expect(
        detail().querySelector('zf-person-avatar zf-avatar')?.classList.contains('bg-verified'),
      ).toBe(true);
      expect(text).not.toContain('Conferência');
      expect(byText('button', 'Aprovar cadastro')).toBeNull();
      expect(byText('button', 'Pedir ajuste')).toBeNull();
      expect(text).toContain('A decisão fica registrada com data e responsável.');
    });

    it('leaves out "por ..." when the case does not say who decided', async () => {
      api.get.mockImplementation((id) =>
        Promise.resolve(caseOf(id, { status: 'approved', reviewedAt: '2026-12-16T20:02:00Z' })),
      );
      await render('/admin?aba=verificados');

      expect(textOf(detail())).toContain(
        'Decisão registrada em 16/12/2026 às 17:02. O perfil aparece na busca para os clientes.',
      );
    });

    it('moves to the "Com ajuste" tab: the reason sent to the person, red, with the date of the request', async () => {
      api.list.mockImplementation((status) =>
        Promise.resolve(
          status === 'needs-adjustment'
            ? {
                counts: { inReview: 3, approved: 18, needsAdjustment: 1 },
                items: [{ ...ITEMS[ID_LUCIANO], reviewedAt: '2026-12-14T14:00:00Z' }],
              }
            : queue(ID_CARLOS),
        ),
      );
      api.get.mockImplementation((id) =>
        Promise.resolve(
          caseOf(id, {
            status: 'needs-adjustment',
            note: 'A foto do comprovante está cortada.\nEnvie de novo.',
            reviewedAt: '2026-12-16T18:20:00Z',
          }),
        ),
      );
      await render('/admin?aba=ajuste');

      expect(textOf($$('zf-queue-list a')[0])).toBe(
        'LC Luciano C. Precisa de ajuste Ar-condicionado Ajuste pedido há 3 dias',
      );
      const text = textOf(detail());
      expect(text).toContain('Motivo enviado à pessoa');
      expect(text).toContain('A foto do comprovante está cortada. Envie de novo.');
      expect(text).toContain(
        'Pedido em 16/12/2026 às 15:20. Quando a pessoa enviar de novo, o cadastro volta para a fila.',
      );
      expect(text).toContain('Precisa de ajuste');
      expect(byText('button', 'Aprovar cadastro')).toBeNull();
    });

    it('shows the note of the reason as plain text, never as markup', async () => {
      api.get.mockImplementation((id) =>
        Promise.resolve(
          caseOf(id, {
            status: 'needs-adjustment',
            note: '<img src=x onerror=alert(1)><b>negrito</b>',
            reviewedAt: '2026-12-16T18:20:00Z',
          }),
        ),
      );
      await render('/admin?aba=ajuste');

      expect(textOf(detail())).toContain('<img src=x onerror=alert(1)><b>negrito</b>');
      expect(detail().querySelector('b')).toBeNull();
    });

    it('shows the empty queue with the words of the board, and reads the queue again on "Atualizar a fila"', async () => {
      api.list.mockResolvedValue({
        counts: { inReview: 0, approved: 18, needsAdjustment: 2 },
        items: [],
      });
      await render();

      const empty = $('section[aria-label="Lista vazia"]')!;
      expect(textOf(empty.querySelector('h2')!)).toBe('Nenhum cadastro esperando conferência');
      expect(textOf(empty)).toContain(
        'Quando um profissional enviar os documentos, ele aparece aqui. Os que já foram decididos ficam nas outras abas.',
      );
      expect($('[aria-label="Cadastro selecionado"]')).toBeNull();
      expect($$('[role="tab"]').map(textOf)[0]).toBe('Na fila (0)');

      api.list.mockResolvedValue(queue(ID_THIAGO));
      await click(byText('button', 'Atualizar a fila'));

      expect($('section[aria-label="Lista vazia"]')).toBeNull();
      expect($$('zf-queue-list a')).toHaveLength(1);
    });

    it.each([
      ['/admin?aba=verificados', 'Nenhum cadastro verificado ainda', 'Atualizar a lista'],
      ['/admin?aba=ajuste', 'Nenhum cadastro com ajuste pedido', 'Atualizar a lista'],
    ])('has its own words for the empty tab %s', async (address, title, action) => {
      api.list.mockResolvedValue({
        counts: { inReview: 0, approved: 0, needsAdjustment: 0 },
        items: [],
      });
      await render(address);

      expect(textOf($('section[aria-label="Lista vazia"] h2')!)).toBe(title);
      expect(byText('section[aria-label="Lista vazia"] button', action)).not.toBeNull();
    });

    it('says the list did not load, and tries again', async () => {
      api.list.mockRejectedValueOnce(apiFailure(500, 'http.500'));
      await render();

      expect(textOf($('[role="alert"]')!)).toBe(
        'Não foi possível carregar a lista agora. Confira a conexão e tente de novo.',
      );
      expect($$('[role="tab"]').map(textOf)).toEqual(['Na fila', 'Verificados', 'Com ajuste']);

      await click(byText('button', 'Tentar de novo'));

      expect($('[role="alert"]')).toBeNull();
      expect($$('zf-queue-list a')).toHaveLength(3);
    });

    it('says the case does not exist when the address points to one that is gone', async () => {
      api.get.mockRejectedValue(apiFailure(404, 'marketplace.verification.not_found'));
      await render(`/admin?cadastro=${ID_THIAGO}`);

      expect(textOf(detail())).toContain('Não encontramos esse cadastro.');
      api.get.mockImplementation((id) => Promise.resolve(caseOf(id)));
      await click(byText('button', 'Voltar para a fila'));
      expect(url()).toBe(`/admin?cadastro=${ID_CARLOS}`);
    });

    it('says the case did not open, and tries again', async () => {
      api.get.mockRejectedValueOnce(apiFailure(500, 'http.500'));
      await render(`/admin?cadastro=${ID_THIAGO}`);

      expect(textOf(detail())).toContain('Não foi possível abrir o cadastro agora.');
      await click(byText('button', 'Tentar de novo'));

      expect(textOf(detail().querySelector('h2')!)).toBe('Thiago A.');
    });

    it('moves between the tabs with the arrow keys, Home and End, opening the one that gets the focus', async () => {
      await render();
      const press = async (key: string): Promise<void> => {
        $('[role="tab"][aria-selected="true"]')!.dispatchEvent(
          new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }),
        );
        await settle();
      };

      await press('ArrowRight');
      expect(url()).toContain('aba=verificados');
      await press('ArrowRight');
      expect(url()).toContain('aba=ajuste');
      await press('ArrowRight');
      expect(url()).not.toContain('aba=');
      await press('ArrowLeft');
      expect(url()).toContain('aba=ajuste');
      await press('Home');
      expect(url()).not.toContain('aba=');
      await press('End');
      expect(url()).toContain('aba=ajuste');
      expect(document.activeElement?.id).toBe('tab-ajuste');
      await press('a');
      expect(url()).toContain('aba=ajuste');
    });

    it('only the open tab is in the tab order', async () => {
      await render();

      expect($$('[role="tab"]').map((tab) => tab.getAttribute('tabindex'))).toEqual([
        '0',
        '-1',
        '-1',
      ]);
      expect($('[role="tabpanel"]')?.getAttribute('aria-labelledby')).toBe('tab-fila');
    });

    it('has the menu with the number of cases waiting, and the other places lead to "Em breve"', async () => {
      await render();

      const side = $('aside')!;
      expect(side.getAttribute('aria-label')).toBe('Menu do painel administrativo');
      expect(side.querySelector('zf-logo-link a')?.getAttribute('href')).toBe('/');
      const items = [...side.querySelectorAll('nav a')];
      expect(items.map(textOf)).toEqual([
        'Visão geral',
        'Verificação Esperando conferência: 3',
        'Pedidos',
        'Pagamentos',
        'Disputas',
        'Serviços',
      ]);
      expect(items.map((item) => item.getAttribute('href'))).toEqual([
        '/em-breve',
        '/admin',
        '/em-breve',
        '/em-breve',
        '/em-breve',
        '/admin/servicos',
      ]);
      expect(items.map((item) => item.getAttribute('aria-current'))).toEqual([
        null,
        'page',
        null,
        null,
        null,
        null,
      ]);
    });

    it('has no number in the menu when nobody is waiting', async () => {
      api.list.mockResolvedValue({
        counts: { inReview: 0, approved: 1, needsAdjustment: 0 },
        items: [],
      });
      await render();

      expect(textOf($('aside nav a[aria-current="page"]')!)).toBe('Verificação');
    });

    it('signs out from the menu', async () => {
      await render();

      await click(byText('aside button', 'Sair'));

      expect(auth.signOut).toHaveBeenCalledTimes(1);
    });
  });

  describe('on a phone', () => {
    it('starts with the list: the title, the tabs and the cards, and no case open', async () => {
      await render('/admin', false);

      expect(textOf($('h1')!)).toBe('Verificação');
      expect($$('zf-queue-list a')).toHaveLength(3);
      expect($('section[aria-label="Cadastro selecionado"]')).toBeNull();
      expect(api.get).not.toHaveBeenCalled();
      expect(url()).toBe('/admin');
    });

    it('opens the case in its own screen, with the way back, and without the "Ampliar" links', async () => {
      await render('/admin', false);

      await click($$('zf-queue-list a')[0]);

      expect(url()).toBe(`/admin?cadastro=${ID_CARLOS}`);
      expect($('zf-queue-list')).toBeNull();
      expect($('[role="tablist"]')).toBeNull();
      expect(textOf($('h1')!)).toBe('Verificação');
      expect(textOf(detail())).toContain('Toque na foto para ampliar.');
      expect(byText('zf-document-tile button', 'Ampliar')).toBeNull();
      expect($('button[aria-label="Voltar para a fila"]')).not.toBeNull();
      await click($('button[aria-label="Ampliar: Selfie segurando o documento"]'));
      expect(textOf(zoom()!)).toContain('3 de 4');
    });

    it('goes back to the list with the button, and with the back of the browser', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`, false);

      await click($('button[aria-label="Voltar para a fila"]'));
      expect(url()).toBe('/admin');
      expect($$('zf-queue-list a')).toHaveLength(3);

      await click($$('zf-queue-list a')[1]);
      await TestBed.inject(Router).navigateByUrl('/admin');
      await settle();
      expect($('section[aria-label="Cadastro selecionado"]')).toBeNull();
    });

    it('asks for the adjustment in a sheet, not inside the case', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`, false);

      await click(byText('button', 'Pedir ajuste'));

      const dialog = $('[role="dialog"]')!;
      expect(dialog.getAttribute('aria-labelledby')).toBe('adjust-title');
      expect(textOf(dialog.querySelector('h2')!)).toBe('Pedir ajuste');
      expect(document.activeElement?.id).toBe('adjust-note');
      expect($('section[aria-label="Pedir ajuste"]')).toBeNull();

      await click(byText('[role="dialog"] button', 'Cancelar'));
      expect($('[role="dialog"]')).toBeNull();
    });

    it('approves from the sheet and goes back to the list with the warning', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`, false);
      for (const box of checks()) {
        await click(box);
      }
      await click(byText('button', 'Aprovar cadastro'));
      api.list.mockResolvedValue(queue(ID_LUCIANO, ID_THIAGO));

      await click(byText('[role="dialog"] button', 'Aprovar cadastro'));

      expect(url()).toBe('/admin');
      expect(textOf($('main [role="status"]')!)).toBe(
        'Cadastro de Carlos D. aprovado. A pessoa vai receber um aviso por SMS.',
      );
      expect($$('zf-queue-list a')).toHaveLength(2);
    });

    it('has the bottom bar with five places and the number of cases waiting on "Verificação"', async () => {
      await render('/admin', false);

      const nav = $('nav[aria-label="Navegação do painel"]')!;
      const items = [...nav.querySelectorAll('a')];
      expect(items.map(textOf)).toEqual([
        'Visão geral',
        'Esperando conferência: 3 Verificação',
        'Pedidos',
        'Disputas',
        'Mais',
      ]);
      expect(items[4].getAttribute('href')).toBe('/admin/servicos');
      expect(items[1].getAttribute('aria-current')).toBe('page');
      expect(items[1].className).toContain('text-link');
    });

    it('has the top bar with the logo, the badge and the circle with the initials', async () => {
      await render('/admin', false);

      const top = $('header')!;
      expect(top.querySelector('zf-logo-link a')?.getAttribute('href')).toBe('/');
      expect(textOf(top)).toContain('Administração');
      expect(textOf(top.querySelector('a[aria-label="Meu perfil"]')!)).toBe('AT');
    });

    it('hides the top bar while a case is open, so the back arrow comes first, and brings it back on the list', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`, false);

      expect($('header')).toBeNull();
      expect($('button[aria-label="Voltar para a fila"]')).not.toBeNull();

      $('button[aria-label="Voltar para a fila"]')!.click();
      await settle();

      expect($('header zf-logo')).not.toBeNull();
    });

    it('keeps the status chip at its own size, not stretched to the row', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`, false);

      const chip = $('zf-case-view zf-status-chip')!;
      expect(chip.parentElement!.className).toContain('max-md:basis-full');
      expect(chip.className).not.toContain('basis-full');
    });

    it('follows the screen when it is turned wide: the first case opens beside the list', async () => {
      await render('/admin', false);
      expect(url()).toBe('/admin');

      media.setWide(true);
      await settle();

      expect(url()).toBe(`/admin?cadastro=${ID_CARLOS}`);
      expect($$('zf-queue-list a')).toHaveLength(3);
      expect(textOf($('h1')!)).toBe('Verificação de profissionais');
    });
  });

  describe('the circle with the initials', () => {
    it('says AD when the account has no name yet', async () => {
      installMatchMedia(false, true);
      TestBed.configureTestingModule({
        providers: [
          provideRouter([{ path: 'admin', component: VerificationPage }]),
          fakeAuthStore('authenticated', { ...USER, name: null, roles: ['admin'] }).provider,
          { provide: AdminVerificationApi, useValue: api },
          { provide: AdminCatalogApi, useValue: { get: getCatalog } },
        ],
      });
      harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/admin');
      page = harness.routeNativeElement!;
      document.body.appendChild(page);
      await settle();

      const who = $$('zf-admin-who').find((el) => !el.closest('header'))!;
      expect(textOf(who)).toBe('Administração AD');
    });
  });

  describe('the profile photo', () => {
    const removeButton = (): HTMLButtonElement | undefined =>
      ($$('zf-case-view button') as HTMLButtonElement[]).find((b) => textOf(b) === 'Remover foto');
    const confirm = (): HTMLElement | null => $('zf-remove-photo [role="dialog"]');
    const inConfirm = (label: string): HTMLButtonElement =>
      [...confirm()!.querySelectorAll('button')].find((b) => textOf(b) === label)!;
    const press = async (button: HTMLButtonElement): Promise<void> => {
      button.click();
      await settle();
    };

    beforeEach(() => {
      const withPhoto = { ...ITEMS[ID_CARLOS], photoId: 'p-carlos' };
      api.list.mockResolvedValue({ ...queue(ID_LUCIANO), items: [withPhoto, ITEMS[ID_LUCIANO]] });
      api.get.mockImplementation((id) =>
        Promise.resolve(caseOf(id, { photoId: id === ID_CARLOS ? 'p-carlos' : null })),
      );
    });

    it('is shown on the row and on the case, read once, with the initials for who has none', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`);

      const [carlos, luciano] = $$('zf-queue-list zf-person-avatar');
      const inCase = $('zf-case-view zf-person-avatar img') as HTMLImageElement;
      expect(carlos.querySelector('img')!.src).toMatch(/^blob:/);
      expect(inCase.src).toBe(carlos.querySelector('img')!.src);
      expect(luciano.querySelector('img')).toBeNull();
      expect(textOf(luciano)).toBe('LC');
      expect(api.personPhoto.mock.calls).toEqual([[ID_CARLOS]]);
    });

    it('leaves the initials when the photo does not load', async () => {
      api.personPhoto.mockImplementation(() => failing(apiFailure(500, 'x')));

      await render(`/admin?cadastro=${ID_CARLOS}`);

      expect($('zf-person-avatar img')).toBeNull();
      expect(textOf($('zf-case-view zf-person-avatar')!)).toBe('CD');
    });

    it('is let go when the screen closes', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`);
      const url = ($('zf-case-view zf-person-avatar img') as HTMLImageElement).src;

      await harness.navigateByUrl('/em-breve');

      expect(released).toHaveBeenCalledWith(url);
    });

    it('is not kept when it arrives after the screen closed', async () => {
      let arrive!: (photo: Blob) => void;
      api.personPhoto.mockReturnValue(new Promise((resolve) => (arrive = resolve)));
      await render(`/admin?cadastro=${ID_CARLOS}`);
      await harness.navigateByUrl('/em-breve');
      const made = objectUrls.mock.calls.length;

      arrive(new Blob(['x']));
      await settle();

      expect(objectUrls).toHaveBeenCalledTimes(made);
    });

    it('has its own section with the reason to remove it, only for who has a photo', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`);
      expect(textOf($('section[aria-labelledby="case-photo"]')!)).toBe(
        'Foto de perfil Os clientes veem esta foto. Remova se for imprópria ou se não mostrar a pessoa. Remover foto',
      );

      await harness.navigateByUrl(`/admin?cadastro=${ID_LUCIANO}`);
      await settle();
      expect($('section[aria-labelledby="case-photo"]')).toBeNull();
    });

    it('asks before removing, and "Manter foto" changes nothing', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`);

      await press(removeButton()!);
      expect(textOf(confirm()!)).toContain('Remover a foto de Carlos D.?');
      expect(textOf(confirm()!)).toContain('A pessoa vê o aviso em “Editar perfil”');
      await press(inConfirm('Manter foto'));

      expect(confirm()).toBeNull();
      expect(api.takeDownPhoto).not.toHaveBeenCalled();
      expect(removeButton()).toBeDefined();
    });

    it('removes it from the row and from the case, says so, and keeps the conference', async () => {
      await render(`/admin?cadastro=${ID_CARLOS}`);
      checks()[0].click();
      await settle();

      await press(removeButton()!);
      await press(inConfirm('Remover'));

      expect(api.takeDownPhoto.mock.calls).toEqual([[ID_CARLOS]]);
      expect(confirm()).toBeNull();
      expect($('zf-person-avatar img')).toBeNull();
      expect($('section[aria-labelledby="case-photo"]')).toBeNull();
      expect(textOf($('zf-notice')!)).toBe('A foto de perfil de Carlos D. foi removida.');
      expect(checks()[0].checked).toBe(true);
      expect(api.get).toHaveBeenCalledTimes(1);
    });

    it('sends it once however many times it is pressed, and says when it fails', async () => {
      let refuse!: (reason: Error) => void;
      api.takeDownPhoto.mockReturnValueOnce(new Promise((_, reject) => (refuse = reject)));
      await render(`/admin?cadastro=${ID_CARLOS}`);
      await press(removeButton()!);

      await press(inConfirm('Remover'));
      expect(inConfirm('Remover').getAttribute('aria-busy')).toBe('true');
      await press(inConfirm('Remover'));
      expect(api.takeDownPhoto).toHaveBeenCalledTimes(1);
      refuse(apiFailure(500, 'x'));
      await settle();

      expect(textOf(confirm()!)).toContain('Não conseguimos remover a foto agora.');
      expect(inConfirm('Remover').getAttribute('aria-busy')).toBeNull();
      await press(inConfirm('Remover'));
      expect(confirm()).toBeNull();
      expect($('zf-person-avatar img')).toBeNull();
    });

    it.each(['ok', 'fail'])(
      'does not touch the next case when the answer (%s) comes late',
      async (answer) => {
        let finish!: () => void;
        api.takeDownPhoto.mockReturnValue(
          new Promise((resolve, reject) => {
            finish = () => {
              if (answer === 'ok') {
                resolve();
              } else {
                reject(new Error('sem rede'));
              }
            };
          }),
        );
        await render(`/admin?cadastro=${ID_CARLOS}`);
        await press(removeButton()!);
        await press(inConfirm('Remover'));

        await harness.navigateByUrl(`/admin?cadastro=${ID_LUCIANO}`);
        await settle();
        finish();
        await settle();

        expect(textOf(detail())).toContain('Luciano C.');
        expect($('zf-notice')).toBeNull();
        expect(confirm()).toBeNull();
        expect($$('zf-queue-list zf-person-avatar img')).toHaveLength(answer === 'ok' ? 0 : 1);
      },
    );
  });
});
