import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import {
  CATALOG,
  CURITIBA,
  CatalogFake,
  fakeCatalog,
  servicesOf,
} from '../../../testing/catalog-fakes';
import { Harness, renderPage } from '../../../testing/login-harness';
import { expectBackLinks, expectFormPageChrome } from '../../../testing/page-chrome';
import { CurrentUser } from '../../core/auth/auth.models';
import { AtenderPage } from './atender-page';
import { ProfessionalProfileApi } from './professional-profile.api';
import { ProfessionalProfile, VerificationStatus } from './professional-profile.models';

const PROFESSIONAL: CurrentUser = { ...USER, roles: ['client', 'professional'] };
const SAVED: ProfessionalProfile = {
  services: [...servicesOf('plumbing'), 'electrical-shower', 'old-service'],
  cities: ['itajai', 'blumenau'],
  about: 'Há 8 anos faço instalações.',
  updatedAt: '2026-12-15T12:00:00Z',
  verification: { status: 'incomplete', note: '', documents: [] },
};
const withStatus = (status: VerificationStatus): ProfessionalProfile => ({
  ...SAVED,
  verification: { status, note: '', documents: [] },
});
const TOO_LONG = 'Confira a descrição: ela aceita só texto, com até 300 caracteres.';

interface ProfileApiMock {
  get: jest.Mock<ProfessionalProfileApi['get']>;
  save: jest.Mock<ProfessionalProfileApi['save']>;
}

describe('AtenderPage', () => {
  let h: Harness<AtenderPage>;
  let auth: AuthStoreFake;
  let profileApi: ProfileApiMock;
  let catalog: CatalogFake;

  /** `setup` mexe nos falsos antes da página abrir (o que a API responde ao abrir, por exemplo). */
  const render = async (
    user: CurrentUser | null = USER,
    setup: (auth: AuthStoreFake, api: ProfileApiMock) => void = () => undefined,
    offered: Parameters<typeof fakeCatalog>[0] = CATALOG,
  ): Promise<void> => {
    catalog = fakeCatalog(offered);
    auth = fakeAuthStore('authenticated', user);
    profileApi = {
      get: jest.fn<ProfessionalProfileApi['get']>().mockRejectedValue(apiFailure(404, 'x')),
      save: jest.fn<ProfessionalProfileApi['save']>().mockResolvedValue(SAVED),
    };
    setup(auth, profileApi);
    h = await renderPage(AtenderPage, [
      auth.provider,
      catalog.provider,
      { provide: ProfessionalProfileApi, useValue: profileApi },
    ]);
  };

  const serviceBoxes = () => h.$$<HTMLInputElement>('zf-option-cards input');
  const pills = () => h.$$('zf-pill-checks label');
  const cityBoxes = () => h.$$<HTMLInputElement>('zf-check-list input');
  const about = () => h.$<HTMLTextAreaElement>('zf-text-area textarea')!;
  const counter = () => textOf(h.$('zf-text-area .counter')!);
  const submitButton = () => h.$<HTMLButtonElement>('button[type="submit"]')!;
  const alerts = () => h.$$('[role="alert"]').map(textOf);
  const checked = (boxes: HTMLInputElement[]) => boxes.map((box) => box.checked);

  const choose = async (boxes: () => HTMLInputElement[], ...indexes: number[]): Promise<void> => {
    for (const index of indexes) {
      await h.click(boxes()[index]);
    }
  };
  const write = async (text: string): Promise<void> => {
    about().value = text;
    about().dispatchEvent(new Event('input'));
    await h.settle();
  };
  /** O mínimo para salvar: um serviço e uma cidade. */
  const fillRequired = async (): Promise<void> => {
    await choose(serviceBoxes, 3);
    await choose(cityBoxes, 0);
  };

  afterEach(() => {
    jest.restoreAllMocks();
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  describe('the page', () => {
    beforeEach(() => render());

    it('has the title "Atender pelo Zelafy", the web header and footer, and no tab bar', () => {
      expectFormPageChrome(h, 'Atender pelo Zelafy');
    });

    it('goes back to the profile from two places: the square button on the phone and "Perfil" on the web', () => {
      expectBackLinks(h, { href: '/perfil', ariaLabel: 'Voltar para o Perfil', webText: 'Perfil' });
    });

    it('shows step 1 of 2 with the text of each size and a progress bar that only the eyes see', () => {
      const bars = h.$('form [aria-hidden="true"]')!;

      expect(bars.children).toHaveLength(2);
      expect(h.text()).toContain('Passo 1 de 2 · serviços e cidades');
      expect(h.text()).toContain('Passo 1 de 2 · seus serviços e cidades');
    });

    it('asks the three questions of the design, each with its help line', () => {
      expect(h.$$('h2').map(textOf)).toEqual([
        'Que serviços você faz?',
        'Onde você atende?',
        'Sobre você',
      ]);
      expect(h.text()).toContain('Escolha um ou mais. Você pode mudar depois.');
      expect(h.text()).toContain('Começamos por estas cidades de Santa Catarina.');
      expect(h.text()).toContain('Opcional. Conte há quanto tempo trabalha e o que faz de melhor.');
    });

    it('offers the six services and the six cities, with nothing marked', () => {
      expect(h.$$('zf-option-cards label').map(textOf)).toEqual([
        'Ar-condicionado',
        'Reparos gerais',
        'Limpeza',
        'Elétrica',
        'Hidráulica',
        'Pintura',
      ]);
      expect(h.$$('zf-check-list label').map(textOf)).toEqual([
        'Blumenau',
        'Florianópolis',
        'Balneário Camboriú',
        'Itapema',
        'Joinville',
        'Itajaí',
      ]);
      expect(checked(serviceBoxes())).toEqual(Array(6).fill(false));
      expect(checked(cityBoxes())).toEqual(Array(6).fill(false));
    });

    it('names each group with its heading and ties it to its help line', () => {
      const groups = h.$$('zf-option-cards, zf-check-list');

      expect(groups.map((group) => group.getAttribute('aria-labelledby'))).toEqual([
        'services-title',
        'cities-title',
      ]);
      expect(groups.map((group) => group.getAttribute('aria-describedby'))).toEqual([
        'services-hint',
        'cities-hint',
      ]);
      expect(h.$('#services-title')!.tagName).toBe('H2');
      expect(h.$('#cities-title')!.tagName).toBe('H2');
    });

    it('has the description box, empty, with the example, the limit of 300 and the counter', () => {
      expect(textOf(h.$('zf-text-area label')!)).toBe('Descrição');
      expect(about().value).toBe('');
      expect(about().getAttribute('placeholder')).toBe(
        'Ex.: 8 anos de experiência em instalação e manutenção de ar-condicionado.',
      );
      expect(about().getAttribute('maxlength')).toBe('300');
      expect(counter()).toBe('0 de 300 caracteres');
    });

    it('has "Continuar" and "Voltar", side by side on the web, and "Voltar" only on the web', () => {
      const back = h.$<HTMLAnchorElement>('form a[href="/perfil"]')!;

      expect(textOf(submitButton())).toBe('Continuar');
      expect(textOf(back)).toBe('Voltar');
      expect(back.classList.contains('hidden')).toBe(true);
      expect(back.classList.contains('md:flex')).toBe(true);
      expect(submitButton().parentElement!.className).toContain('md:flex-row');
    });

    it('does not ask for the profile of someone who is not a professional yet', () => {
      expect(profileApi.get).not.toHaveBeenCalled();
      expect(auth.loadUser).not.toHaveBeenCalled();
    });

    it('counts what is written under the box', async () => {
      await write('Instalo split.');

      expect(counter()).toBe('14 de 300 caracteres');
    });
  });

  describe('someone who is a professional', () => {
    it('shows the form filled with what was saved, in the order of the options', async () => {
      await render(PROFESSIONAL, (_auth, api) => api.get.mockResolvedValue(SAVED));

      expect(profileApi.get).toHaveBeenCalledTimes(1);
      expect(checked(serviceBoxes())).toEqual([false, false, false, true, true, false]);
      expect(checked(cityBoxes())).toEqual([true, false, false, false, false, true]);
      expect(about().value).toBe('Há 8 anos faço instalações.');
      expect(counter()).toBe('27 de 300 caracteres');
    });

    it('sends back what was saved, in the order of the options and without the codes the page does not offer, when nothing is touched', async () => {
      await render(PROFESSIONAL, (_auth, api) => api.get.mockResolvedValue(SAVED));

      await h.submit();

      expect(profileApi.save).toHaveBeenCalledWith({
        services: ['electrical-shower', ...servicesOf('plumbing')],
        cities: ['blumenau', 'itajai'],
        about: 'Há 8 anos faço instalações.',
      });
    });

    it('shows "Carregando seus dados…" and no form while the profile is on its way', async () => {
      const pending = deferred<ProfessionalProfile>();
      await render(PROFESSIONAL, (_auth, api) => api.get.mockReturnValue(pending.promise));

      expect(h.$('[role="status"]')!.textContent.trim()).toBe('Carregando seus dados…');
      expect(h.$('form')).toBeNull();

      pending.resolve(SAVED);
      await h.settle();

      expect(h.$('[role="status"]')).toBeNull();
      expect(h.$('form')).not.toBeNull();
    });

    it('shows an empty form when the person never saved step 1 (404), as someone who chose "Profissional" at signup', async () => {
      await render(PROFESSIONAL, (_auth, api) =>
        api.get.mockRejectedValue(apiFailure(404, 'marketplace.professional_profile.not_found')),
      );

      expect(h.$('form')).not.toBeNull();
      expect(checked(serviceBoxes())).toEqual(Array(6).fill(false));
      expect(about().value).toBe('');
    });

    it.each([
      ['a connection failure', networkFailure()],
      ['a server error', apiFailure(500, 'internal.error')],
      ['a refusal', apiFailure(401, 'identity.session.invalid')],
    ])('says it could not load on %s, and shows no form', async (_cause, failure) => {
      await render(PROFESSIONAL, (_auth, api) => api.get.mockRejectedValue(failure));

      expect(alerts()).toEqual(['Não deu para carregar seus dados agora.']);
      expect(h.$('form')).toBeNull();
      expect(h.$('[role="status"]')).toBeNull();
    });
  });

  describe('the catalog', () => {
    it('shows the services of the chosen category, all marked, and saves only what is left', async () => {
      await render();
      await fillRequired();

      expect(pills().map(textOf)).toEqual([
        'Tomadas e interruptores',
        'Chuveiro',
        'Luminárias',
        'Quadro de energia',
      ]);
      await h.click(pills()[1].querySelector('input'));
      await h.submit();

      expect(profileApi.save).toHaveBeenCalledWith({
        services: [
          'electrical-outlets-and-switches',
          'electrical-light-fixtures',
          'electrical-panel',
        ],
        cities: ['blumenau'],
        about: '',
      });
    });

    it('does not open the form when the catalog does not come, because there is nothing to choose', async () => {
      await render(USER, undefined, 'failed');

      expect(catalog.load).toHaveBeenCalledTimes(1);
      expect(alerts()).toEqual(['Não deu para carregar seus dados agora.']);
      expect(h.$('form')).toBeNull();
    });

    it('writes the state of each city, and does not say "de Santa Catarina", once one is outside it', async () => {
      await render(USER, undefined, {
        ...CATALOG,
        cities: [CATALOG.cities[0], CURITIBA],
      });

      expect(h.$$('zf-check-list label').map(textOf)).toEqual(['Blumenau, SC', 'Curitiba, PR']);
      expect(textOf(h.$('#cities-hint')!)).toBe('Começamos por estas cidades.');
    });
  });

  describe('when the user did not come', () => {
    it('reads the user again, and goes on with the form when it comes', async () => {
      await render(null, (store) =>
        store.loadUser.mockImplementation(() => {
          store.user.set(USER);
          return Promise.resolve(true);
        }),
      );

      expect(auth.loadUser).toHaveBeenCalledTimes(1);
      expect(h.$('form')).not.toBeNull();
      expect(profileApi.get).not.toHaveBeenCalled();
    });

    it('asks for the profile when the user that comes is a professional', async () => {
      await render(null, (store, api) => {
        api.get.mockResolvedValue(SAVED);
        store.loadUser.mockImplementation(() => {
          store.user.set(PROFESSIONAL);
          return Promise.resolve(true);
        });
      });

      expect(profileApi.get).toHaveBeenCalledTimes(1);
      expect(about().value).toBe('Há 8 anos faço instalações.');
    });

    it('says so and shows no form when it still does not come, but lets the person go back', async () => {
      await render(null);

      expect(auth.loadUser).toHaveBeenCalledTimes(1);
      expect(alerts()).toEqual(['Não deu para carregar seus dados agora.']);
      expect(h.$('form')).toBeNull();
      expect(h.$$('main a').map((a) => a.getAttribute('href'))).toEqual(['/perfil', '/perfil']);
    });
  });

  describe('choosing', () => {
    beforeEach(() => render());

    it('marks a service and a city when they are clicked, and unmarks them when clicked again', async () => {
      await choose(serviceBoxes, 0, 2);
      await choose(cityBoxes, 4);
      expect(checked(serviceBoxes())).toEqual([true, false, true, false, false, false]);
      expect(checked(cityBoxes())).toEqual([false, false, false, false, true, false]);

      await choose(serviceBoxes, 0);
      await choose(cityBoxes, 4);

      expect(checked(serviceBoxes())).toEqual([false, false, true, false, false, false]);
      expect(checked(cityBoxes())).toEqual(Array(6).fill(false));
    });
  });

  describe('saving', () => {
    beforeEach(() => render());

    it('sends the codes of the services and the cities in the order of the options, and the description as written', async () => {
      await choose(serviceBoxes, 5, 3, 0);
      await choose(cityBoxes, 5, 1);
      await write('Há 8 anos faço instalações.');

      await h.submit();

      expect(profileApi.save).toHaveBeenCalledWith({
        services: servicesOf('air-conditioning', 'electrical', 'painting'),
        cities: ['florianopolis', 'itajai'],
        about: 'Há 8 anos faço instalações.',
      });
    });

    it('sends an empty description when the person writes nothing: it is optional', async () => {
      await fillRequired();

      await h.submit();

      expect(profileApi.save).toHaveBeenCalledWith({
        services: servicesOf('electrical'),
        cities: ['blumenau'],
        about: '',
      });
      expect(alerts()).toHaveLength(0);
    });

    it('also saves with the button, and does not reload the page', async () => {
      await fillRequired();
      const event = new Event('submit', { cancelable: true });

      h.$('form')!.dispatchEvent(event);
      await h.settle();
      await h.click(submitButton());

      expect(event.defaultPrevented).toBe(true);
      expect(profileApi.save).toHaveBeenCalledTimes(2);
    });

    it('renews the session, reads the person again, and only then goes on to the documents', async () => {
      const calls: string[] = [];
      profileApi.save.mockImplementation(() => {
        calls.push('save');
        return Promise.resolve(SAVED);
      });
      auth.renewSession.mockImplementation(() => {
        calls.push('renew');
        return Promise.resolve('renewed');
      });
      auth.loadUser.mockImplementation(() => {
        calls.push('load');
        return Promise.resolve(true);
      });
      h.navigate.mockImplementation(() => {
        calls.push('navigate');
        return Promise.resolve(true);
      });
      await fillRequired();

      await h.submit();

      expect(calls).toEqual(['save', 'renew', 'load', 'navigate']);
      expect(h.navigate).toHaveBeenCalledWith('/atender/documentos');
    });

    it.each<[VerificationStatus, string]>([
      ['incomplete', '/atender/documentos'],
      ['needs-adjustment', '/atender/documentos'],
      ['in-review', '/perfil'],
      ['approved', '/perfil'],
    ])(
      'goes on to %s: the documents while they can still change, the Profile once they are locked (%s)',
      async (status, destination) => {
        profileApi.save.mockResolvedValue(withStatus(status));
        await fillRequired();

        await h.submit();

        expect(h.navigate).toHaveBeenCalledTimes(1);
        expect(h.navigate).toHaveBeenCalledWith(destination);
      },
    );

    it('still goes on when the session could not be renewed for lack of connection', async () => {
      auth.renewSession.mockResolvedValue('unavailable');
      await fillRequired();

      await h.submit();

      expect(auth.loadUser).toHaveBeenCalledTimes(1);
      expect(auth.expireSession).not.toHaveBeenCalled();
      expect(h.navigate).toHaveBeenCalledWith('/atender/documentos');
    });

    it('sends the person to sign in again when the session is gone, without going on', async () => {
      auth.renewSession.mockResolvedValue('invalid');
      await fillRequired();

      await h.submit();

      expect(auth.expireSession).toHaveBeenCalledTimes(1);
      expect(auth.loadUser).not.toHaveBeenCalled();
      expect(h.navigate).not.toHaveBeenCalled();
    });

    it('does not send twice while the first request runs, and marks the button as busy', async () => {
      const pending = deferred<ProfessionalProfile>();
      profileApi.save.mockReturnValue(pending.promise);
      await fillRequired();

      await h.submit();
      await h.submit();
      expect(submitButton().getAttribute('aria-busy')).toBe('true');
      pending.resolve(SAVED);
      await h.settle();
      await h.settle(); // salvar, renovar a sessão, ler a pessoa e navegar: uma cadeia de esperas

      expect(profileApi.save).toHaveBeenCalledTimes(1);
      expect(h.navigate).toHaveBeenCalledWith('/atender/documentos');
      expect(submitButton().getAttribute('aria-busy')).toBeNull();
    });
  });

  describe('what is missing', () => {
    beforeEach(() => render());

    it('asks for a service and a city when nothing is chosen, without calling the API', async () => {
      await h.submit();

      expect(alerts()).toEqual([
        'Escolha pelo menos um serviço para continuar.',
        'Escolha pelo menos uma cidade para continuar.',
      ]);
      expect(profileApi.save).not.toHaveBeenCalled();
      expect(h.navigate).not.toHaveBeenCalled();
    });

    it('asks only for what is missing', async () => {
      await choose(serviceBoxes, 1);
      await h.submit();
      expect(alerts()).toEqual(['Escolha pelo menos uma cidade para continuar.']);

      await choose(serviceBoxes, 1);
      await choose(cityBoxes, 2);
      await h.submit();
      expect(alerts()).toEqual(['Escolha pelo menos um serviço para continuar.']);
      expect(profileApi.save).not.toHaveBeenCalled();
    });

    it('ties each error to its group for the screen reader', async () => {
      await h.submit();

      expect(h.$('zf-option-cards')!.getAttribute('aria-describedby')).toBe(
        'services-hint services-problem',
      );
      expect(h.$('zf-check-list')!.getAttribute('aria-describedby')).toBe(
        'cities-hint cities-problem',
      );
      expect(h.$('#services-problem')!.getAttribute('role')).toBe('alert');
      expect(h.$('#cities-problem')!.getAttribute('role')).toBe('alert');
    });

    it('takes each error away as soon as that group is touched', async () => {
      await h.submit();

      await choose(serviceBoxes, 0);
      expect(alerts()).toEqual(['Escolha pelo menos uma cidade para continuar.']);
      expect(h.$('zf-option-cards')!.getAttribute('aria-describedby')).toBe('services-hint');

      await choose(cityBoxes, 0);
      expect(alerts()).toHaveLength(0);
    });
  });

  describe('when the API does not accept it', () => {
    beforeEach(async () => {
      await render();
      await fillRequired();
    });

    it.each([
      ['Services', 'Confira os serviços escolhidos e tente de novo.'],
      ['Cities', 'Confira as cidades escolhidas e tente de novo.'],
      ['About', TOO_LONG],
    ])(
      'shows the problem of the field %s where it belongs, and keeps what was chosen',
      async (field, text) => {
        await write('Texto');
        profileApi.save.mockRejectedValue(
          apiFailure(400, 'validation.failed', { errors: { [field]: ['x'] } }),
        );

        await h.submit();

        expect(alerts()).toEqual([text]);
        expect(checked(serviceBoxes())[3]).toBe(true);
        expect(checked(cityBoxes())[0]).toBe(true);
        expect(about().value).toBe('Texto');
        expect(h.navigate).not.toHaveBeenCalled();
        expect(auth.renewSession).not.toHaveBeenCalled();
      },
    );

    it('marks the description box as invalid and ties the error to it', async () => {
      profileApi.save.mockRejectedValue(
        apiFailure(400, 'validation.failed', { errors: { About: ['x'] } }),
      );

      await h.submit();

      expect(about().getAttribute('aria-invalid')).toBe('true');
      expect(about().getAttribute('aria-describedby')).toContain('about-problem');
    });

    it('shows every field the API names, and takes the description error away when it is edited', async () => {
      profileApi.save.mockRejectedValue(
        apiFailure(400, 'validation.failed', { errors: { Services: ['x'], About: ['x'] } }),
      );

      await h.submit();
      expect(alerts()).toHaveLength(2);

      await write('Outro texto');
      expect(alerts()).toEqual(['Confira os serviços escolhidos e tente de novo.']);
    });

    it('says it could not save when the 400 names no field of this page', async () => {
      profileApi.save.mockRejectedValue(
        apiFailure(400, 'validation.failed', { errors: { Other: ['x'] } }),
      );

      await h.submit();

      expect(alerts()).toEqual([
        'Não conseguimos salvar agora. Confira sua conexão e tente de novo.',
      ]);
    });

    it('only reads field problems from a 400: the same words in a server error do not count', async () => {
      profileApi.save.mockRejectedValue(
        apiFailure(500, 'internal.error', { errors: { Services: ['x'] } }),
      );

      await h.submit();

      expect(alerts()).toEqual([
        'Não conseguimos salvar agora. Confira sua conexão e tente de novo.',
      ]);
    });

    it.each([
      ['a connection failure', networkFailure()],
      ['a server error', apiFailure(500, 'internal.error')],
      ['a conflict', apiFailure(409, 'identity.profile.incomplete')],
    ])(
      'says it could not save on %s, keeps what was chosen and lets the person try again',
      async (_cause, failure) => {
        profileApi.save.mockRejectedValueOnce(failure);

        await h.submit();
        expect(alerts()).toEqual([
          'Não conseguimos salvar agora. Confira sua conexão e tente de novo.',
        ]);
        expect(checked(serviceBoxes())[3]).toBe(true);
        expect(h.navigate).not.toHaveBeenCalled();

        await h.submit();
        expect(alerts()).toHaveLength(0);
        expect(h.navigate).toHaveBeenCalledWith('/atender/documentos');
      },
    );
  });
});
