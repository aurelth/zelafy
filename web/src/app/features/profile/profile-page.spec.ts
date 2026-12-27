import { jest } from '@jest/globals';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { CatalogFake, fakeCatalog, servicesOf } from '../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { CurrentUser } from '../../core/auth/auth.models';
import { ProfessionalProfileApi } from '../atender/professional-profile.api';
import { ProfessionalProfile, VerificationStatus } from '../atender/professional-profile.models';
import { ProfilePage } from './profile-page';

const SAVED: ProfessionalProfile = {
  services: servicesOf('air-conditioning', 'electrical'),
  cities: ['blumenau', 'itajai'],
  about: '8 anos de experiência.',
  updatedAt: '2026-12-16T12:00:00Z',
  verification: { status: 'incomplete', note: '', documents: [] },
};
const withStatus = (status: VerificationStatus, note = ''): ProfessionalProfile => ({
  ...SAVED,
  verification: { status, note, documents: [] },
});

describe('ProfilePage', () => {
  let auth: AuthStoreFake;
  let catalog: CatalogFake;
  let get: jest.Mock<ProfessionalProfileApi['get']>;
  let fixture: ComponentFixture<ProfilePage>;

  /** `get` é o que a API responde ao pedido do perfil de profissional (só feito para quem é profissional). */
  const render = async (
    user: CurrentUser | null = USER,
    setup: (get: jest.Mock<ProfessionalProfileApi['get']>) => void = () => undefined,
  ): Promise<HTMLElement> => {
    installMatchMedia(false);
    auth = fakeAuthStore('authenticated', user);
    catalog = fakeCatalog();
    get = jest.fn<ProfessionalProfileApi['get']>().mockResolvedValue(SAVED);
    setup(get);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        auth.provider,
        catalog.provider,
        { provide: ProfessionalProfileApi, useValue: { get } },
      ],
    });
    fixture = TestBed.createComponent(ProfilePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const card = (page: HTMLElement): HTMLElement => page.querySelector('section')!;

  describe('the "Painel administrativo" card', () => {
    const ADMIN: CurrentUser = { ...USER, roles: ['client', 'admin'] };
    const adminCard = (page: HTMLElement): HTMLElement | null =>
      page.querySelector('zf-admin-card');
    const titles = (page: HTMLElement): string[] =>
      [...page.querySelectorAll('main h2')].map(textOf);

    it('appears for an admin, with the button to the panel', async () => {
      const page = await render(ADMIN);

      expect(adminCard(page)).not.toBeNull();
      expect(textOf(adminCard(page)!.querySelector('h2')!)).toBe('Painel administrativo');
      expect(adminCard(page)!.querySelector('a')?.getAttribute('href')).toBe('/admin');
    });

    it('does not appear for a client, a professional or when it is not known who the person is', async () => {
      expect(adminCard(await render(USER))).toBeNull();
      TestBed.resetTestingModule();
      expect(adminCard(await render({ ...USER, roles: ['client', 'professional'] }))).toBeNull();
      TestBed.resetTestingModule();
      expect(adminCard(await render(null))).toBeNull();
    });

    it('comes right after the data of the person and before the invitation to attend', async () => {
      const page = await render(ADMIN);
      const children = [...page.querySelectorAll('main > *')];

      // O título, os dados da pessoa, "Editar perfil" (no celular) e, então, o cartão.
      expect(children[1]).toBe(page.querySelector('section[aria-label="Seus dados"]'));
      expect(children[3]).toBe(adminCard(page));
      expect(titles(page).slice(0, 2)).toEqual([
        'Painel administrativo',
        'Quer atender pelo Zelafy?',
      ]);
    });

    it('shows the badge "Administração" next to the other role of the admin', async () => {
      const page = await render(ADMIN);
      const badges = [...page.querySelectorAll('section[aria-label="Seus dados"] li')].map(textOf);

      expect(badges).toEqual(['Cliente', 'Administração']);
    });

    it('keeps the invitation to attend: an admin can also be a client who wants to attend', async () => {
      const page = await render(ADMIN);

      expect(textOf(page)).toContain('Quer atender pelo Zelafy?');
    });
  });

  it('has the title "Perfil" and no field to fill in (editing has its own page)', async () => {
    const page = await render();

    expect(textOf(page.querySelector('h1')!)).toBe('Perfil');
    expect(page.querySelector('input, textarea, select')).toBeNull();
  });

  describe('"Editar perfil"', () => {
    const links = (page: HTMLElement): HTMLAnchorElement[] =>
      [...page.querySelectorAll<HTMLAnchorElement>('main a')].filter(
        (a) => textOf(a) === 'Editar perfil',
      );

    it('is a link to the edit page, once inside the card for the web and once below it for the phone', async () => {
      const page = await render();
      const [onWeb, onPhone] = links(page);

      expect(links(page)).toHaveLength(2);
      expect(onWeb.getAttribute('href')).toBe('/perfil/editar');
      expect(onPhone.getAttribute('href')).toBe('/perfil/editar');
      expect(card(page).contains(onWeb)).toBe(true);
      expect(card(page).contains(onPhone)).toBe(false);
      expect(onWeb.parentElement!.className).toContain('hidden md:block');
      expect(onPhone.parentElement!.className).toContain('md:hidden');
      expect(onWeb.querySelector('zf-icon')).not.toBeNull();
    });

    it('is not offered when the user did not come: there is nothing to edit yet', async () => {
      expect(links(await render(null))).toHaveLength(0);
    });
  });

  describe('"Quer atender pelo Zelafy?"', () => {
    const offer = (page: HTMLElement): Element | null =>
      page.querySelector('section[aria-labelledby="offer-title"]');

    it('invites a client, with the approved text and a link to the first step of "Atender"', async () => {
      const section = offer(await render())!;

      expect(textOf(section.querySelector('h2')!)).toBe('Quer atender pelo Zelafy?');
      expect(textOf(section)).toContain(
        'Receba pedidos de clientes perto de você. Você continua podendo pedir serviços com a mesma conta.',
      );
      const action = section.querySelector('a')!;
      expect(textOf(action)).toBe('Quero atender');
      expect(action.getAttribute('href')).toBe('/atender');
      expect(section.querySelector('zf-icon')).not.toBeNull();
    });

    it.each<[CurrentUser['roles']]>([[['professional']], [['client', 'professional']]])(
      'is not shown to someone who already attends (roles %j)',
      async (roles) => {
        expect(offer(await render({ ...USER, roles }))).toBeNull();
      },
    );

    it('is not shown when the user did not come', async () => {
      expect(offer(await render(null))).toBeNull();
    });

    it('comes after the card with the person and before the legal links', async () => {
      const page = await render();
      const order = [
        ...page.querySelectorAll(
          'section[aria-label="Seus dados"], section[aria-labelledby="offer-title"], nav[aria-label="Informações"]',
        ),
      ].map(
        (element) => element.getAttribute('aria-label') ?? element.getAttribute('aria-labelledby'),
      );

      expect(order).toEqual(['Seus dados', 'offer-title', 'Informações']);
    });
  });

  it('shows who signed in: initials, name, masked phone and the role', async () => {
    const section = card(await render());

    expect(textOf(section)).toContain('MS');
    expect(textOf(section)).toContain('Marina Souza');
    expect(textOf(section)).toContain('(47) 9****-7766');
    expect([...section.querySelectorAll('li')].map(textOf)).toEqual(['Cliente']);
  });

  it.each<[CurrentUser['roles'], string[]]>([
    [['professional'], ['Profissional']],
    [
      ['client', 'professional'],
      ['Cliente', 'Profissional'],
    ],
    [[], []],
  ])('shows the roles %j as %j', async (roles, labels) => {
    const section = card(await render({ ...USER, roles }));

    expect([...section.querySelectorAll('li')].map(textOf)).toEqual(labels);
  });

  it('does not read the user again when it is already there', async () => {
    await render();

    expect(auth.loadUser).not.toHaveBeenCalled();
  });

  it('says "Sua conta" and tries to read the user again when the name did not come', async () => {
    const section = card(await render(null));

    expect(textOf(section)).toContain('Sua conta');
    expect(textOf(section)).toContain('Não deu para carregar seus dados agora.');
    expect(section.querySelector('li')).toBeNull();
    expect(section.querySelector('zf-icon')).not.toBeNull();
    expect(auth.loadUser).toHaveBeenCalledTimes(1);
  });

  it('has the legal texts and the support link, in this order', async () => {
    const links = [...(await render()).querySelectorAll('nav[aria-label="Informações"] a')].map(
      (a) => [textOf(a), a.getAttribute('href')],
    );

    expect(links).toEqual([
      ['Termos de Uso', '/termos-de-uso'],
      ['Política de Privacidade', '/politica-de-privacidade'],
      ['Fale com o suporte', 'mailto:suporte@zelafy.com'],
    ]);
  });

  it('signs out when "Sair" is pressed', async () => {
    const page = await render();
    const leave = [...page.querySelectorAll('main button')].find((b) => textOf(b) === 'Sair')!;

    leave.dispatchEvent(new MouseEvent('click', { bubbles: true }));

    expect(auth.signOut).toHaveBeenCalledTimes(1);
  });

  it('has the tab bar with "Perfil" as the current page, and the web header and footer', async () => {
    const page = await render();

    expect(page.querySelector('zf-tab-bar a[aria-current="page"]')?.textContent.trim()).toBe(
      'Perfil',
    );
    expect(page.querySelector('zf-site-header')).not.toBeNull();
    expect(page.querySelector('zf-site-footer')).not.toBeNull();
  });

  it('has its own theme button for the phone, hidden on the web where the header has it', async () => {
    const toggle = (await render()).querySelector('main zf-theme-toggle')!;

    expect(toggle.classList.contains('md:hidden')).toBe(true);
  });

  describe('for a professional', () => {
    const PROFESSIONAL: CurrentUser = { ...USER, roles: ['client', 'professional'] };
    const verificationCard = (page: HTMLElement) => page.querySelector('zf-verification-card');
    const professionalCard = (page: HTMLElement) => page.querySelector('zf-professional-card');
    const offer = (page: HTMLElement) =>
      page.querySelector('section[aria-labelledby="offer-title"]');

    it('reads the professional profile once and shows the verification card and "Seu perfil de profissional"', async () => {
      const page = await render(PROFESSIONAL);

      expect(get).toHaveBeenCalledTimes(1);
      expect(verificationCard(page)).not.toBeNull();
      expect(professionalCard(page)).not.toBeNull();
      expect(textOf(professionalCard(page)!)).toContain('Ar-condicionado');
      expect(textOf(professionalCard(page)!)).toContain('Blumenau');
    });

    it.each<[VerificationStatus, string]>([
      ['incomplete', 'Falta enviar'],
      ['in-review', 'Em análise'],
      ['approved', 'Documento verificado'],
      ['needs-adjustment', 'Precisa de ajuste'],
    ])('shows the %s state of the verification as "%s"', async (status, chip) => {
      const page = await render(PROFESSIONAL, (get) => get.mockResolvedValue(withStatus(status)));

      expect(textOf(verificationCard(page)!)).toContain(chip);
    });

    it('puts the verification and the professional profile after the card of the person and before the legal links', async () => {
      const page = await render(PROFESSIONAL);
      const order = [
        ...page.querySelectorAll(
          'section[aria-label="Seus dados"], section[aria-labelledby="verification-title"], section[aria-labelledby="professional-title"], nav[aria-label="Informações"]',
        ),
      ].map(
        (element) => element.getAttribute('aria-label') ?? element.getAttribute('aria-labelledby'),
      );

      expect(order).toEqual([
        'Seus dados',
        'verification-title',
        'professional-title',
        'Informações',
      ]);
    });

    it('does not invite someone who already has the professional profile', async () => {
      expect(offer(await render(PROFESSIONAL))).toBeNull();
    });

    it('says "Carregando seu perfil de profissional…" until the profile comes', async () => {
      const pending = deferred<ProfessionalProfile>();
      const page = await render(PROFESSIONAL, (get) => get.mockReturnValue(pending.promise));
      expect(page.querySelector('[role="status"]')?.textContent.trim()).toBe(
        'Carregando seu perfil de profissional…',
      );
      expect(verificationCard(page)).toBeNull();

      pending.resolve(SAVED);
      await Promise.resolve();
      await fixture.whenStable();

      expect(page.querySelector('[role="status"]')).toBeNull();
      expect(verificationCard(page)).not.toBeNull();
    });

    it('has the role but never saved step 1 (404): no cards, no error, and the invitation to start', async () => {
      const page = await render(PROFESSIONAL, (get) =>
        get.mockRejectedValue(apiFailure(404, 'marketplace.professional_profile.not_found')),
      );

      expect(verificationCard(page)).toBeNull();
      expect(professionalCard(page)).toBeNull();
      expect(page.querySelector('[role="alert"]')).toBeNull();
      expect(offer(page)).not.toBeNull();
      expect(offer(page)!.querySelector('a')!.getAttribute('href')).toBe('/atender');
    });

    it.each<[string, ReturnType<typeof networkFailure>]>([
      ['a server error', apiFailure(500, 'internal.error')],
      ['a connection failure', networkFailure()],
    ])('says it could not load on %s and keeps the rest of the page', async (_cause, failure) => {
      const page = await render(PROFESSIONAL, (get) => get.mockRejectedValue(failure));

      expect(textOf(page.querySelector('[role="alert"]')!)).toBe(
        'Não deu para carregar seu perfil de profissional agora.',
      );
      expect(verificationCard(page)).toBeNull();
      expect(professionalCard(page)).toBeNull();
      expect(offer(page)).toBeNull();
      expect(page.querySelector('nav[aria-label="Informações"]')).not.toBeNull();
      expect([...page.querySelectorAll('main button')].some((b) => textOf(b) === 'Sair')).toBe(
        true,
      );
    });

    it.each<[string, CurrentUser | null]>([
      ['a client', USER],
      ['nobody (the person did not load)', null],
    ])('does not ask for the professional profile for %s', async (_who, user) => {
      const page = await render(user);

      expect(get).not.toHaveBeenCalled();
      expect(verificationCard(page)).toBeNull();
      expect(professionalCard(page)).toBeNull();
    });

    it('asks for the profile when the person arrives after the page opened, and only once', async () => {
      const page = await render(null);
      expect(get).not.toHaveBeenCalled();

      auth.user.set(PROFESSIONAL);
      await fixture.whenStable();
      auth.user.set({ ...PROFESSIONAL, name: 'Marina S.' });
      await fixture.whenStable();

      expect(get).toHaveBeenCalledTimes(1);
      expect(verificationCard(page)).not.toBeNull();
    });
  });
});
