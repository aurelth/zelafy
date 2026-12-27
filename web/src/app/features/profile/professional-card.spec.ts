import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { textOf } from '../../../testing/auth-store-fake';
import { CATALOG, CURITIBA, fakeCatalog, servicesOf } from '../../../testing/catalog-fakes';
import { ProfessionalProfile } from '../atender/professional-profile.models';
import { ProfessionalCard } from './professional-card';

const PROFILE: ProfessionalProfile = {
  services: [...servicesOf('electrical', 'air-conditioning')].reverse(),
  cities: ['itajai', 'blumenau'],
  about: '8 anos de experiência em instalação e manutenção de ar-condicionado.',
  updatedAt: '2026-12-16T12:00:00Z',
  verification: { status: 'incomplete', note: '', documents: [] },
};

describe('ProfessionalCard', () => {
  const render = async (
    profile: ProfessionalProfile = PROFILE,
    catalog = CATALOG,
  ): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), fakeCatalog(catalog).provider],
    });
    const fixture = TestBed.createComponent(ProfessionalCard);
    fixture.componentRef.setInput('profile', profile);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  const group = (page: HTMLElement, title: string): HTMLElement =>
    [...page.querySelectorAll<HTMLElement>('h3')].find((h3) => textOf(h3) === title)!
      .parentElement!;
  const chips = (page: HTMLElement, title: string): string[] =>
    [...group(page, title).querySelectorAll('li')].map(textOf);

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('is a section named "Seu perfil de profissional", with what the clients see in the subtitle', async () => {
    const page = await render();

    expect(page.querySelector('section')!.getAttribute('aria-labelledby')).toBe(
      'professional-title',
    );
    expect(textOf(page.querySelector('#professional-title')!)).toBe('Seu perfil de profissional');
    expect(textOf(page.querySelector('section p')!)).toBe(
      'É o que os clientes veem no seu perfil.',
    );
  });

  it('lists the services by name, in the order of the catalog and not of the API', async () => {
    expect(chips(await render(), 'Serviços')).toEqual(['Ar-condicionado', 'Elétrica']);
  });

  it('says which services when the person does not do all of the category', async () => {
    const page = await render({
      ...PROFILE,
      services: ['electrical-light-fixtures', 'electrical-shower', ...servicesOf('painting')],
    });

    expect(chips(page, 'Serviços')).toEqual(['Elétrica: Chuveiro e Luminárias', 'Pintura']);
  });

  it('writes the state of each city once Zelafy serves a city outside Santa Catarina', async () => {
    const wider = { ...CATALOG, cities: [...CATALOG.cities, CURITIBA] };
    const page = await render({ ...PROFILE, cities: ['curitiba', 'blumenau'] }, wider);

    expect(chips(page, 'Cidades')).toEqual(['Blumenau, SC', 'Curitiba, PR']);
  });

  it('lists the cities by name, in the order of the catalog', async () => {
    expect(chips(await render(), 'Cidades')).toEqual(['Blumenau', 'Itajaí']);
  });

  it('leaves out a code the catalog does not know anymore', async () => {
    const page = await render({
      ...PROFILE,
      services: ['old-service', ...servicesOf('plumbing')],
      cities: ['gaspar', 'joinville'],
    });

    expect(chips(page, 'Serviços')).toEqual(['Hidráulica']);
    expect(chips(page, 'Cidades')).toEqual(['Joinville']);
  });

  it('draws an icon on every chip: the icon of the service, the pin of the city', async () => {
    const page = await render();

    for (const title of ['Serviços', 'Cidades']) {
      const items = [...group(page, title).querySelectorAll('li')];
      expect(items.every((item) => item.querySelector('zf-icon') !== null)).toBe(true);
    }
    const pin = group(page, 'Cidades').querySelector('path')!.getAttribute('d');
    const service = group(page, 'Serviços').querySelector('path')!.getAttribute('d');
    expect(pin).toBe('M12 21s-6.5-5.6-6.5-11a6.5 6.5 0 0 1 13 0c0 5.4-6.5 11-6.5 11z');
    expect(service).not.toBe(pin);
  });

  it('shows the description under "Sobre você"', async () => {
    const page = await render();

    expect(textOf(group(page, 'Sobre você').querySelector('p')!)).toBe(PROFILE.about);
  });

  it('keeps the line breaks of the description, as plain text', async () => {
    const page = await render({ ...PROFILE, about: 'Linha 1\nLinha 2 <b>x</b>' });
    const text = group(page, 'Sobre você').querySelector('p')!;

    expect(text.textContent.trim()).toBe('Linha 1\nLinha 2 <b>x</b>');
    expect(text.classList.contains('whitespace-pre-line')).toBe(true);
    expect(text.querySelector('b')).toBeNull();
  });

  it.each([[''], ['   \n ']])(
    'leaves out "Sobre você" when there is no description (%j)',
    async (about) => {
      const page = await render({ ...PROFILE, about });

      expect([...page.querySelectorAll('h3')].map(textOf)).toEqual(['Serviços', 'Cidades']);
    },
  );

  it('has two ways to edit, both to step 1: "Editar" on the web and the wide button on the phone', async () => {
    const links = [...(await render()).querySelectorAll<HTMLAnchorElement>('a')];

    expect(links.map(textOf)).toEqual(['Editar', 'Editar perfil de profissional']);
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/atender', '/atender']);
    expect(links[0].getAttribute('aria-label')).toBe('Editar perfil de profissional');
    expect(links[0].classList.contains('hidden')).toBe(true);
    expect(links[0].classList.contains('md:flex')).toBe(true);
    expect(links[1].classList.contains('md:hidden')).toBe(true);
  });
});
