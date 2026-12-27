import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AddressFake, fakeAddressApi, waitingPlace } from '../../../testing/address-fakes';
import { USER, apiFailure, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { fakeCatalog } from '../../../testing/catalog-fakes';
import { installMatchMedia } from '../../../testing/match-media';
import { WaitingListPage } from './waiting-list-page';

@Component({ template: '' })
class Page {}

describe('WaitingListPage', () => {
  let address: AddressFake;
  let auth: AuthStoreFake;

  beforeEach(() => {
    address = fakeAddressApi();
  });

  const open = async (
    path = '4204202',
    user: typeof USER | null = USER,
    catalog = fakeCatalog(),
  ) => {
    installMatchMedia(false);
    auth = fakeAuthStore('authenticated', user);
    TestBed.configureTestingModule({
      providers: [
        // As mesmas opções do app: a página lê o código da cidade do endereço.
        provideRouter([
          { path: '', pathMatch: 'full', component: Page },
          { path: 'lista-de-espera/:ibge', component: WaitingListPage },
        ]),
        auth.provider,
        catalog.provider,
        address.provider,
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/lista-de-espera/${path}`);
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;
    const main = (): HTMLElement => page.querySelector('main')!;
    return {
      main,
      url: () => TestBed.inject(Router).url,
      press: async (name: string): Promise<void> => {
        [...main().querySelectorAll('button')].find((b) => textOf(b) === name)!.click();
        await harness.fixture.whenStable();
      },
    };
  };

  it('invites the person to the waiting list of the city of the address', async () => {
    const { main } = await open();

    expect(address.waitingList).toHaveBeenCalledWith(4204202);
    expect(textOf(main().querySelector('h1')!)).toBe('Lista de espera');
    expect(textOf(main().querySelector('zf-chip')!)).toBe('Fora da área');
    expect(textOf(main().querySelector('h2')!)).toBe('Ainda não atendemos Chapecó');
    expect(textOf(main())).toContain(
      'Estamos começando por Blumenau, Florianópolis, Balneário Camboriú, Itapema, Joinville e Itajaí. Entre na lista de espera e avisamos você quando chegarmos à sua cidade.',
    );
  });

  it('does not say where we start while the catalog has not come', async () => {
    const { main } = await open('4204202', USER, fakeCatalog('failed'));

    expect(textOf(main())).not.toContain('Estamos começando');
    expect(textOf(main())).toContain('Entre na lista de espera e avisamos você');
  });

  it('puts the person on the list and says how they will be told', async () => {
    const { main, press, url } = await open();

    await press('Entrar na lista de espera');

    expect(address.joinWaitingList).toHaveBeenCalledWith(4204202);
    expect(textOf(main().querySelector('zf-chip')!)).toBe('Na lista');
    expect(textOf(main().querySelector('h2')!)).toBe('Você está na lista de espera');
    expect(textOf(main().querySelector('[role="status"]')!)).toBe(
      `Vamos avisar pelo celular ${USER.maskedPhone} assim que o Zelafy chegar a Chapecó. Não precisa fazer mais nada.`,
    );

    await press('Voltar ao início');
    expect(url()).toBe('/');
  });

  it('shows someone who is already on the list that they are, reading who they are when it is not known yet', async () => {
    address.waitingList.mockResolvedValue(waitingPlace({ joined: true }));
    const { main } = await open('4204202', null);

    expect(auth.loadUser).toHaveBeenCalledTimes(1);
    expect(textOf(main())).toContain('Vamos avisar pelo seu celular assim que');
    expect(address.joinWaitingList).not.toHaveBeenCalled();
  });

  it('says so when it could not put the person on the list, and lets them try again', async () => {
    address.joinWaitingList.mockRejectedValueOnce(networkFailure());
    const { main, press } = await open();

    await press('Entrar na lista de espera');
    expect(textOf(main().querySelector('[role="alert"]')!)).toBe(
      'Não deu para entrar na lista agora. Confira a conexão e tente de novo.',
    );

    await press('Entrar na lista de espera');
    expect(main().querySelector('[role="alert"]')).toBeNull();
    expect(textOf(main())).toContain('Você está na lista de espera');
  });

  it('sends one request when the person presses twice', async () => {
    const { main } = await open();
    const button = [...main().querySelectorAll('button')].find((b) =>
      textOf(b).startsWith('Entrar na lista'),
    )!;

    button.click();
    button.click();

    expect(address.joinWaitingList).toHaveBeenCalledTimes(1);
  });

  it('goes to the home page to type another postal code', async () => {
    const { press, url } = await open();

    await press('Trocar o CEP');

    expect(url()).toBe('/');
  });

  it('says so when the list could not be read, and lets the person try again', async () => {
    address.waitingList.mockRejectedValueOnce(networkFailure());
    const { main, press } = await open();

    expect(textOf(main().querySelector('[role="alert"]')!)).toBe(
      'Não deu para carregar a lista de espera agora.',
    );

    await press('Tentar de novo');
    expect(textOf(main())).toContain('Ainda não atendemos Chapecó');
  });

  describe('goes to the home page', () => {
    it('when the city is already served', async () => {
      address.waitingList.mockResolvedValue(waitingPlace({ served: true }));

      expect((await open()).url()).toBe('/');
    });

    it('when the city does not exist', async () => {
      address.waitingList.mockRejectedValue(apiFailure(404, 'marketplace.city.not_found'));

      expect((await open('9999999')).url()).toBe('/');
    });

    it('when the address does not have the code of a city, without asking the server', async () => {
      expect((await open('chapeco')).url()).toBe('/');
      expect(address.waitingList).not.toHaveBeenCalled();
    });

    it('when the city was turned on just before the person joined', async () => {
      address.joinWaitingList.mockRejectedValue(
        apiFailure(409, 'marketplace.waiting_list.city_open'),
      );
      const { press, url } = await open();

      await press('Entrar na lista de espera');

      expect(url()).toBe('/');
    });
  });
});
