import { jest } from '@jest/globals';
import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { chooseFile, dragEvent, photoFile } from '../../../testing/file-events';
import { Harness, renderPage } from '../../../testing/login-harness';
import { expectBackLinks, expectFormPageChrome, sendSubmit } from '../../../testing/page-chrome';
import { DocumentCard } from './document-card';
import { DocumentsPage } from './documents-page';
import { ProfessionalProfileApi } from './professional-profile.api';
import {
  DocumentType,
  ProfessionalProfile,
  Verification,
  VerificationStatus,
} from './professional-profile.models';

const TYPES: readonly DocumentType[] = ['id-front', 'id-back', 'selfie', 'proof-of-address'];
const FILE_NAMES: Record<DocumentType, string> = {
  'id-front': 'frente.jpg',
  'id-back': 'verso.jpg',
  selfie: 'selfie.png',
  'proof-of-address': 'conta.jpg',
};

const sent = (...types: DocumentType[]) =>
  types.map((type) => ({
    type,
    fileName: FILE_NAMES[type],
    sizeBytes: 1048576,
    uploadedAt: '2026-12-16T12:00:00Z',
  }));
const verification = (status: VerificationStatus, ...types: DocumentType[]): Verification => ({
  status,
  note: '',
  documents: sent(...types),
});
const profile = (v: Verification): ProfessionalProfile => ({
  services: ['electrical'],
  cities: ['blumenau'],
  about: '',
  updatedAt: '2026-12-16T12:00:00Z',
  verification: v,
});

interface ProfileApiMock {
  get: jest.Mock<ProfessionalProfileApi['get']>;
  uploadDocument: jest.Mock<ProfessionalProfileApi['uploadDocument']>;
  removeDocument: jest.Mock<ProfessionalProfileApi['removeDocument']>;
  submitVerification: jest.Mock<ProfessionalProfileApi['submitVerification']>;
}

describe('DocumentsPage', () => {
  let h: Harness<DocumentsPage>;
  let api: ProfileApiMock;

  /** `start` é o que a API devolve ao abrir (o perfil); por padrão, nenhum documento enviado. */
  const render = async (
    start: ProfessionalProfile | HttpErrorResponse = profile(verification('incomplete')),
  ) => {
    api = {
      get: jest.fn<ProfessionalProfileApi['get']>(),
      uploadDocument: jest
        .fn<ProfessionalProfileApi['uploadDocument']>()
        .mockImplementation((type) => Promise.resolve(verification('incomplete', type))),
      removeDocument: jest
        .fn<ProfessionalProfileApi['removeDocument']>()
        .mockResolvedValue(verification('incomplete')),
      submitVerification: jest
        .fn<ProfessionalProfileApi['submitVerification']>()
        .mockResolvedValue(verification('in-review', ...TYPES)),
    };
    if (start instanceof HttpErrorResponse) {
      api.get.mockRejectedValue(start);
    } else {
      api.get.mockResolvedValue(start);
    }
    h = await renderPage(DocumentsPage, [
      fakeAuthStore('authenticated', USER).provider,
      { provide: ProfessionalProfileApi, useValue: api },
    ]);
    await h.settle();
  };

  const cards = () => h.$$('zf-document-card');
  const cardOf = (type: DocumentType): HTMLElement => cards()[TYPES.indexOf(type)];
  const inputOf = (type: DocumentType) =>
    cardOf(type).querySelector<HTMLInputElement>('input[type="file"]')!;
  const zoneOf = (type: DocumentType) => cardOf(type).querySelector('label.zone')!;
  const alertOf = (type: DocumentType) => cardOf(type).querySelector('[role="alert"]');
  const pageAlerts = () => h.$$('form > [role="alert"]').map(textOf);
  const rowOf = (type: DocumentType) => cardOf(type).querySelector('.row');
  const submitButton = () => h.$<HTMLButtonElement>('button[type="submit"]')!;
  const pick = async (type: DocumentType, file = photoFile()): Promise<void> => {
    chooseFile(inputOf(type), file);
    await h.settle();
  };
  const remove = async (type: DocumentType): Promise<void> => {
    await h.click(cardOf(type).querySelector('button.remove'));
  };
  const sentTypes = () => TYPES.filter((type) => rowOf(type) !== null);

  afterEach(() => {
    jest.restoreAllMocks();
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  describe('the page', () => {
    beforeEach(() => render());

    it('has the title "Envie seus documentos", the web header and footer, and no tab bar', () => {
      expectFormPageChrome(h, 'Envie seus documentos');
    });

    it('goes back to step 1 from two places: the square button on the phone and "Atender pelo Zelafy" on the web', () => {
      expectBackLinks(h, {
        href: '/atender',
        ariaLabel: 'Voltar para Atender pelo Zelafy',
        webText: 'Atender pelo Zelafy',
      });
    });

    it('shows step 2 of 2 with both bars filled, only for the eyes', () => {
      const bars = h.$('form [aria-hidden="true"]')!;

      expect(bars.children).toHaveLength(2);
      expect([...bars.children].every((bar) => bar.classList.contains('bg-brand'))).toBe(true);
      expect(h.text()).toContain('Passo 2 de 2 · documentos');
    });

    it('says the documents are only to check who the person is and are not shown to clients', () => {
      const note = [...h.$$('form > div')].find((div) => textOf(div).startsWith('Usamos'))!;

      expect(textOf(note.querySelector('p')!)).toBe(
        'Usamos seus documentos só para conferir quem você é. Eles não aparecem no seu perfil para os clientes.',
      );
      expect(note.querySelector('zf-icon')).not.toBeNull();
    });

    it('says a person on the team checks the documents, with no automatic face comparison', () => {
      const note = [...h.$$('form > div')].find((div) => textOf(div).startsWith('Usamos'))!;

      expect(textOf(note.querySelectorAll('p')[1])).toBe(
        'Quem confere é uma pessoa da nossa equipe. Não fazemos comparação facial automática.',
      );
    });

    it('links to how the data is treated, in a new tab so the photos already sent are not lost', () => {
      const note = [...h.$$('form > div')].find((div) => textOf(div).startsWith('Usamos'))!;
      const link = note.querySelector('a')!;

      expect(textOf(link)).toBe('Veja como tratamos seus dados');
      expect(link.getAttribute('href')).toBe('/politica-de-privacidade');
      expect(link.target).toBe('_blank');
      expect(link.rel).toContain('noopener');
    });

    it('asks for the four documents of the design, in order, each with its hint', () => {
      expect(cards().map((card) => textOf(card.querySelector('h2')!))).toEqual([
        'Frente do documento com foto',
        'Verso do documento',
        'Selfie segurando o documento',
        'Comprovante de residência',
      ]);
      expect(cards().map((card) => textOf(card.querySelector('p')!))).toEqual([
        'RG ou CNH aberta, com o documento inteiro na foto.',
        'A parte de trás, com o mesmo cuidado.',
        'Seu rosto e o documento precisam aparecer juntos, em local iluminado.',
        'Conta de luz, água, telefone ou internet recente, no seu nome.',
      ]);
    });

    it('starts with no photo and no problem', () => {
      expect(sentTypes()).toEqual([]);
      expect(h.$$('[role="alert"]')).toHaveLength(0);
    });

    it('has "Enviar para análise" for both sizes and "Voltar" only on the web, back to step 1', () => {
      const back = h.$$<HTMLAnchorElement>('form a').find((link) => textOf(link) === 'Voltar')!;

      expect(textOf(submitButton())).toBe('Enviar para análise');
      expect(textOf(back)).toBe('Voltar');
      expect(back.getAttribute('href')).toBe('/atender');
      expect(back.classList.contains('hidden')).toBe(true);
    });
  });

  describe('opening the page', () => {
    it('shows "Carregando seus dados…" until the profile comes, and then the form', async () => {
      const pending = deferred<ProfessionalProfile>();
      api = {
        get: jest.fn<ProfessionalProfileApi['get']>().mockReturnValue(pending.promise),
      } as unknown as ProfileApiMock;
      h = await renderPage(DocumentsPage, [
        fakeAuthStore('authenticated', USER).provider,
        { provide: ProfessionalProfileApi, useValue: api },
      ]);
      expect(h.text()).toContain('Carregando seus dados…');
      expect(h.$('form')).toBeNull();

      pending.resolve(profile(verification('incomplete')));
      await h.settle();

      expect(h.text()).not.toContain('Carregando');
      expect(h.$('form')).not.toBeNull();
    });

    it('shows the photos that were already sent', async () => {
      await render(profile(verification('incomplete', 'id-front', 'selfie')));

      expect(sentTypes()).toEqual(['id-front', 'selfie']);
      expect(textOf(rowOf('id-front')!)).toContain('frente.jpg');
      expect(textOf(rowOf('selfie')!)).toContain('1 MB · enviada');
    });

    it('lets the person send again when the team asked for an adjustment, with the four photos in place', async () => {
      await render(
        profile({ ...verification('needs-adjustment', ...TYPES), note: 'Selfie escura' }),
      );

      expect(sentTypes()).toEqual(TYPES);
      expect(h.$('form')).not.toBeNull();
      expect(h.navigate).not.toHaveBeenCalled();
    });

    it.each<[VerificationStatus]>([['in-review'], ['approved']])(
      'goes to the Profile when the verification is %s: the documents do not change anymore',
      async (status) => {
        await render(profile(verification(status, ...TYPES)));

        expect(h.navigate).toHaveBeenCalledTimes(1);
        expect(h.navigate).toHaveBeenCalledWith('/perfil');
        expect(h.$('form')).toBeNull();
      },
    );

    it('goes back to step 1 when the professional profile was never saved (404)', async () => {
      await render(apiFailure(404, 'marketplace.professional_profile.not_found'));

      expect(h.navigate).toHaveBeenCalledWith('/atender');
      expect(h.$('form')).toBeNull();
    });

    it.each<[string, HttpErrorResponse]>([
      ['a server error', apiFailure(500, 'internal.error')],
      ['a connection failure', networkFailure()],
    ])('says it could not load on %s, with no form', async (_cause, failure) => {
      await render(failure);

      expect(h.$$('[role="alert"]').map(textOf)).toEqual([
        'Não deu para carregar seus dados agora.',
      ]);
      expect(h.$('form')).toBeNull();
      expect(h.navigate).not.toHaveBeenCalled();
    });
  });

  describe('sending a photo', () => {
    beforeEach(() => render());

    it('sends the chosen file to the API with the code of that document and shows the photo that came back', async () => {
      const file = photoFile('minha-selfie.jpg');

      await pick('selfie', file);

      expect(api.uploadDocument).toHaveBeenCalledTimes(1);
      expect(api.uploadDocument).toHaveBeenCalledWith('selfie', file);
      expect(sentTypes()).toEqual(['selfie']);
      expect(textOf(rowOf('selfie')!)).toContain('selfie.png');
      expect(zoneOf('selfie')).toBeNull();
      expect(h.$$('[role="alert"]')).toHaveLength(0);
    });

    it('sends the file that was dropped on the zone', async () => {
      const file = photoFile('frente.png', 'image/png');

      dragEvent(zoneOf('id-front'), 'drop', { files: [file] });
      await h.settle();

      expect(api.uploadDocument).toHaveBeenCalledWith('id-front', file);
      expect(sentTypes()).toEqual(['id-front']);
    });

    it('marks only that card as busy while the photo is on its way, and shuts its file field', async () => {
      const pending = deferred<Verification>();
      api.uploadDocument.mockReturnValue(pending.promise);

      await pick('id-back');

      expect(zoneOf('id-back').getAttribute('aria-busy')).toBe('true');
      expect(textOf(zoneOf('id-back'))).toContain('Enviando a foto…');
      expect(inputOf('id-back').disabled).toBe(true);
      expect(zoneOf('id-front').getAttribute('aria-busy')).toBeNull();
      expect(inputOf('id-front').disabled).toBe(false);

      pending.resolve(verification('incomplete', 'id-back'));
      await h.settle();
      expect(sentTypes()).toEqual(['id-back']);
    });

    it('does not send a second time while the first is on its way', async () => {
      const pending = deferred<Verification>();
      api.uploadDocument.mockReturnValue(pending.promise);
      const input = inputOf('selfie');

      await pick('selfie');
      chooseFile(input, photoFile('outra.jpg'));
      await h.settle();

      expect(api.uploadDocument).toHaveBeenCalledTimes(1);
    });

    it('keeps each photo when answers come back out of order: only the line of its own document counts', async () => {
      const slow = deferred<Verification>();
      const fast = deferred<Verification>();
      api.uploadDocument.mockImplementation((type) =>
        type === 'id-front' ? slow.promise : fast.promise,
      );

      await pick('id-front');
      await pick('id-back');
      fast.resolve(verification('incomplete', 'id-back'));
      await h.settle();
      // A resposta atrasada é de antes de o verso chegar: sem o verso, que já está na tela.
      slow.resolve(verification('incomplete', 'id-front'));
      await h.settle();

      expect(sentTypes()).toEqual(['id-front', 'id-back']);
    });

    it('goes on with the other cards while one of them is busy', async () => {
      const pending = deferred<Verification>();
      api.uploadDocument.mockReturnValueOnce(pending.promise);

      await pick('id-front');
      await pick('selfie');

      expect(api.uploadDocument).toHaveBeenCalledTimes(2);
      expect(sentTypes()).toEqual(['selfie']);
    });
  });

  describe('a photo the screen refuses before sending', () => {
    beforeEach(() => render());

    it.each([
      ['a GIF', photoFile('animada.gif', 'image/gif')],
      ['a PDF', photoFile('conta.pdf', 'application/pdf')],
      ['a file with no type', photoFile('sem-tipo', '')],
    ])(
      'says "Envie uma foto em JPG ou PNG." for %s, without calling the API',
      async (_what, file) => {
        await pick('id-front', file);

        expect(textOf(alertOf('id-front')!)).toBe('Envie uma foto em JPG ou PNG.');
        expect(api.uploadDocument).not.toHaveBeenCalled();
        expect(zoneOf('id-front')).not.toBeNull();
      },
    );

    it('says the photo is over 10 MB, without calling the API', async () => {
      await pick('selfie', photoFile('grande.jpg', 'image/jpeg', 10 * 1024 * 1024 + 1));

      expect(textOf(alertOf('selfie')!)).toBe('A foto passa de 10 MB. Envie uma menor.');
      expect(api.uploadDocument).not.toHaveBeenCalled();
    });

    it('takes a photo of exactly 10 MB', async () => {
      await pick('selfie', photoFile('limite.png', 'image/png', 10 * 1024 * 1024));

      expect(api.uploadDocument).toHaveBeenCalledTimes(1);
      expect(alertOf('selfie')).toBeNull();
    });

    it('shows the problem only in the card of the photo, and takes it away on the next try', async () => {
      await pick('id-front', photoFile('x.gif', 'image/gif'));
      expect(h.$$('[role="alert"]')).toHaveLength(1);
      expect(alertOf('id-back')).toBeNull();

      await pick('id-front', photoFile('certa.jpg'));

      expect(alertOf('id-front')).toBeNull();
      expect(sentTypes()).toEqual(['id-front']);
    });
  });

  describe('a photo the API refuses', () => {
    beforeEach(() => render());

    it.each<[string, HttpErrorResponse, string]>([
      [
        'a file that is not a JPG or PNG (the API reads the bytes)',
        apiFailure(400, 'marketplace.document.format_invalid'),
        'Envie uma foto em JPG ou PNG.',
      ],
      [
        'a photo that is too large',
        apiFailure(400, 'marketplace.document.too_large'),
        'A foto passa de 10 MB. Envie uma menor.',
      ],
      [
        'a request the server found too large (413)',
        apiFailure(413, 'http.payload_too_large'),
        'A foto passa de 10 MB. Envie uma menor.',
      ],
      [
        'too many uploads (429)',
        apiFailure(429, 'http.rate_limited', { retryAfterSeconds: 60 }),
        'Muitos envios em pouco tempo. Espere alguns minutos e tente de novo.',
      ],
      [
        'a connection failure',
        networkFailure(),
        'Não conseguimos enviar a foto agora. Confira sua conexão e tente de novo.',
      ],
      [
        'a server error',
        apiFailure(500, 'internal.error'),
        'Não conseguimos enviar a foto agora. Confira sua conexão e tente de novo.',
      ],
    ])('says what happened on %s and lets the person try again', async (_cause, failure, text) => {
      api.uploadDocument.mockRejectedValueOnce(failure);

      await pick('selfie');
      expect(textOf(alertOf('selfie')!)).toBe(text);
      expect(zoneOf('selfie')).not.toBeNull();
      expect(zoneOf('selfie').getAttribute('aria-busy')).toBeNull();
      expect(h.navigate).not.toHaveBeenCalled();

      await pick('selfie');
      expect(alertOf('selfie')).toBeNull();
      expect(sentTypes()).toEqual(['selfie']);
    });

    it('goes to the Profile when the verification is already locked (409)', async () => {
      api.uploadDocument.mockRejectedValueOnce(apiFailure(409, 'marketplace.verification.locked'));

      await pick('selfie');

      expect(h.navigate).toHaveBeenCalledWith('/perfil');
      expect(alertOf('selfie')).toBeNull();
    });

    it('goes back to step 1 when the professional profile is gone (404)', async () => {
      api.uploadDocument.mockRejectedValueOnce(
        apiFailure(404, 'marketplace.professional_profile.not_found'),
      );

      await pick('selfie');

      expect(h.navigate).toHaveBeenCalledWith('/atender');
    });
  });

  describe('removing a photo', () => {
    beforeEach(() => render(profile(verification('incomplete', 'id-front', 'id-back'))));

    it('asks the API to remove that document and shows the zone again', async () => {
      await remove('id-front');

      expect(api.removeDocument).toHaveBeenCalledTimes(1);
      expect(api.removeDocument).toHaveBeenCalledWith('id-front');
      expect(sentTypes()).toEqual(['id-back']);
      expect(zoneOf('id-front')).not.toBeNull();
    });

    it('keeps the photo and says it could not remove it when the call fails', async () => {
      api.removeDocument.mockRejectedValueOnce(networkFailure());

      await remove('id-back');

      expect(sentTypes()).toEqual(['id-front', 'id-back']);
      expect(textOf(alertOf('id-back')!)).toBe(
        'Não conseguimos remover a foto agora. Confira sua conexão e tente de novo.',
      );
    });

    it('marks the row as busy while the photo is being removed, and shuts the button', async () => {
      const pending = deferred<Verification>();
      api.removeDocument.mockReturnValue(pending.promise);

      await remove('id-front');
      await remove('id-front');

      expect(rowOf('id-front')!.getAttribute('aria-busy')).toBe('true');
      expect(cardOf('id-front').querySelector<HTMLButtonElement>('button.remove')!.disabled).toBe(
        true,
      );
      expect(api.removeDocument).toHaveBeenCalledTimes(1);

      pending.resolve(verification('incomplete', 'id-back'));
      await h.settle();
      expect(sentTypes()).toEqual(['id-back']);
    });

    it('removes only once even when two clicks arrive before the screen redraws', async () => {
      const pending = deferred<Verification>();
      api.removeDocument.mockReturnValue(pending.promise);
      const card = h.fixture.debugElement.queryAll(By.directive(DocumentCard))[0];

      card.triggerEventHandler('removed');
      card.triggerEventHandler('removed');
      await h.settle();

      expect(api.removeDocument).toHaveBeenCalledTimes(1);
    });

    it('goes to the Profile when the verification got locked in the meantime', async () => {
      api.removeDocument.mockRejectedValueOnce(apiFailure(409, 'marketplace.verification.locked'));

      await remove('id-front');

      expect(h.navigate).toHaveBeenCalledWith('/perfil');
    });
  });

  describe('sending to review', () => {
    it('asks for the missing documents without calling the API', async () => {
      await render(profile(verification('incomplete', 'id-front', 'id-back', 'selfie')));

      await h.submit();

      expect(pageAlerts()).toEqual(['Faltam documentos. Envie os quatro para continuar.']);
      expect(api.submitVerification).not.toHaveBeenCalled();
      expect(h.navigate).not.toHaveBeenCalled();
    });

    it('sends the four photos to review and goes to the Profile, where the state is', async () => {
      await render(profile(verification('incomplete', ...TYPES)));

      await h.submit();

      expect(api.submitVerification).toHaveBeenCalledTimes(1);
      expect(h.navigate).toHaveBeenCalledWith('/perfil');
      expect(pageAlerts()).toEqual([]);
    });

    it('counts the photos sent on this very page, one by one', async () => {
      await render();
      for (const type of TYPES) {
        await pick(type);
      }

      await h.submit();

      expect(api.submitVerification).toHaveBeenCalledTimes(1);
      expect(h.navigate).toHaveBeenCalledWith('/perfil');
    });

    it('marks the button as busy and sends only once while the request runs', async () => {
      await render(profile(verification('incomplete', ...TYPES)));
      const pending = deferred<Verification>();
      api.submitVerification.mockReturnValue(pending.promise);

      await h.submit();
      await h.submit();
      expect(submitButton().getAttribute('aria-busy')).toBe('true');
      pending.resolve(verification('in-review', ...TYPES));
      await h.settle();

      expect(api.submitVerification).toHaveBeenCalledTimes(1);
      expect(submitButton().getAttribute('aria-busy')).toBeNull();
    });

    it('waits for a photo that is still on its way instead of sending without it', async () => {
      await render(profile(verification('incomplete', 'id-front', 'id-back', 'selfie')));
      const pending = deferred<Verification>();
      api.uploadDocument.mockReturnValue(pending.promise);
      await pick('proof-of-address');

      await h.submit();

      expect(api.submitVerification).not.toHaveBeenCalled();
      expect(pageAlerts()).toEqual([]);
    });

    it('takes the old problem away when the person tries again', async () => {
      await render(profile(verification('incomplete', 'id-front')));
      await h.submit();
      expect(pageAlerts()).toHaveLength(1);

      await pick('id-back');

      expect(pageAlerts()).toEqual([]);
    });

    it.each<[string, HttpErrorResponse, string]>([
      [
        'documents missing on the API side (409)',
        apiFailure(409, 'marketplace.verification.documents_missing'),
        'Faltam documentos. Envie os quatro para continuar.',
      ],
      [
        'too many requests (429)',
        apiFailure(429, 'http.rate_limited'),
        'Muitos envios em pouco tempo. Espere alguns minutos e tente de novo.',
      ],
      [
        'a connection failure',
        networkFailure(),
        'Não conseguimos enviar para análise agora. Confira sua conexão e tente de novo.',
      ],
      [
        'a server error',
        apiFailure(500, 'internal.error'),
        'Não conseguimos enviar para análise agora. Confira sua conexão e tente de novo.',
      ],
    ])(
      'says what happened on %s, stays on the page and lets the person try again',
      async (_cause, failure, text) => {
        await render(profile(verification('incomplete', ...TYPES)));
        api.submitVerification.mockRejectedValueOnce(failure);

        await h.submit();
        expect(pageAlerts()).toEqual([text]);
        expect(h.navigate).not.toHaveBeenCalled();
        expect(submitButton().getAttribute('aria-busy')).toBeNull();

        await h.submit();
        expect(pageAlerts()).toEqual([]);
        expect(h.navigate).toHaveBeenCalledWith('/perfil');
      },
    );

    it('goes to the Profile when the verification is already locked (409)', async () => {
      await render(profile(verification('incomplete', ...TYPES)));
      api.submitVerification.mockRejectedValueOnce(
        apiFailure(409, 'marketplace.verification.locked'),
      );

      await h.submit();

      expect(h.navigate).toHaveBeenCalledWith('/perfil');
      expect(pageAlerts()).toEqual([]);
    });

    it('prevents the browser from submitting the form by itself', async () => {
      await render(profile(verification('incomplete', ...TYPES)));
      const event = await sendSubmit(h);

      expect(event.defaultPrevented).toBe(true);
    });
  });
});
