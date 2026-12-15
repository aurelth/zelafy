import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { USER, apiFailure, deferred, networkFailure } from '../../../testing/auth-fakes';
import { AuthStoreFake, fakeAuthStore, textOf } from '../../../testing/auth-store-fake';
import { Harness, renderPage } from '../../../testing/login-harness';
import { CurrentUser } from '../../core/auth/auth.models';
import { EditProfilePage } from './edit-profile-page';

describe('EditProfilePage', () => {
  let h: Harness<EditProfilePage>;
  let auth: AuthStoreFake;

  const render = async (user: CurrentUser | null = USER): Promise<void> => {
    auth = fakeAuthStore('authenticated', user);
    h = await renderPage(EditProfilePage, [auth.provider]);
  };

  const nameInput = () => h.$<HTMLInputElement>('input[autocomplete="name"]')!;
  const phoneInput = () => h.$<HTMLInputElement>('input#phone')!;
  const save = () => h.$<HTMLButtonElement>('button[type="submit"]')!;
  const cancel = () => h.$<HTMLAnchorElement>('form a[href="/perfil"]')!;
  const chips = () => h.$$('section[aria-labelledby="account-type"] li').map(textOf);
  const alerts = () => h.$$('[role="alert"]').map(textOf);

  afterEach(() => {
    jest.restoreAllMocks();
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  describe('the page', () => {
    beforeEach(() => render());

    it('has the title "Editar perfil", the web header and footer, and no tab bar', () => {
      expect(textOf(h.$('h1')!)).toBe('Editar perfil');
      expect(h.$('zf-site-header')).not.toBeNull();
      expect(h.$('zf-site-footer')).not.toBeNull();
      expect(h.$('zf-tab-bar')).toBeNull();
    });

    it('goes back to the profile from two places: the square button on the phone and "Perfil" on the web', () => {
      const [phone, web] = h.$$<HTMLAnchorElement>('main > div a');

      expect([phone.getAttribute('href'), web.getAttribute('href')]).toEqual([
        '/perfil',
        '/perfil',
      ]);
      expect([phone.getAttribute('aria-label'), web.getAttribute('aria-label')]).toEqual([
        'Voltar para o Perfil',
        'Voltar para o Perfil',
      ]);
      expect(phone.classList.contains('md:hidden')).toBe(true);
      expect(web.classList.contains('hidden')).toBe(true);
      expect(textOf(web)).toBe('Perfil');
    });

    it('shows the name as a field to edit, filled with the name of today', () => {
      expect(textOf(h.$('label[for]')!)).toBe('Nome completo');
      expect(nameInput().value).toBe('Marina Souza');
      expect(nameInput().getAttribute('maxlength')).toBe('80');
      expect(nameInput().getAttribute('placeholder')).toBe('Nome e sobrenome');
    });

    it('shows the phone locked: masked, read only, with the reason written under it', () => {
      expect(textOf(h.$('label[for="phone"]')!)).toBe('Celular');
      expect(phoneInput().value).toBe('(47) 9****-7766');
      expect(phoneInput().readOnly).toBe(true);
      expect(h.$('#phone-help')!.textContent.trim()).toBe(
        'O celular é o seu acesso e não pode ser trocado aqui. Para trocar, fale com o suporte.',
      );
      expect(phoneInput().getAttribute('aria-describedby')).toBe('phone-help');
      expect(phoneInput().parentElement!.querySelector('zf-icon')).not.toBeNull();
    });

    it('shows the account type, and says how to start attending when there is no professional role', () => {
      expect(chips()).toEqual(['Cliente']);
      expect(h.text()).toContain('Para atender clientes, use “Quero atender” no seu perfil.');
    });

    it('has "Salvar alterações" and "Cancelar", side by side on the web', () => {
      expect(textOf(save())).toBe('Salvar alterações');
      expect(textOf(cancel())).toBe('Cancelar');
      expect(save().parentElement!.className).toContain('md:flex-row');
    });

    it('does not read the user again when it is already there', () => {
      expect(auth.loadUser).not.toHaveBeenCalled();
    });
  });

  it.each<[CurrentUser['roles'], string[]]>([
    [['professional'], ['Profissional']],
    [
      ['client', 'professional'],
      ['Cliente', 'Profissional'],
    ],
  ])('for the roles %j shows %j and does not point to "Quero atender"', async (roles, labels) => {
    await render({ ...USER, roles });

    expect(chips()).toEqual(labels);
    expect(h.text()).not.toContain('Quero atender');
  });

  describe('saving', () => {
    beforeEach(() => render());

    it('sends the trimmed name, keeps the answer in the session and goes back to the profile', async () => {
      const renamed: CurrentUser = { ...USER, name: 'Marina de Souza Lima' };
      h.api.updateProfile.mockResolvedValue(renamed);
      await h.type(nameInput(), '  Marina de Souza Lima ');

      await h.submit();

      expect(h.api.updateProfile).toHaveBeenCalledWith({ name: 'Marina de Souza Lima' });
      expect(auth.setUser).toHaveBeenCalledWith(renamed);
      expect(h.navigate).toHaveBeenCalledWith('/perfil');
    });

    it('does not reload the page when the form is submitted', async () => {
      const event = new Event('submit', { cancelable: true });

      h.$('form')!.dispatchEvent(event);
      await h.settle();

      expect(event.defaultPrevented).toBe(true);
    });

    it('also saves with the button', async () => {
      h.api.updateProfile.mockResolvedValue({ ...USER, name: 'Marina Lima' });
      await h.type(nameInput(), 'Marina Lima');

      await h.click(save());

      expect(h.api.updateProfile).toHaveBeenCalledTimes(1);
    });

    it('only goes back when the name did not change, without calling the API', async () => {
      await h.type(nameInput(), '  Marina Souza  ');

      await h.submit();

      expect(h.api.updateProfile).not.toHaveBeenCalled();
      expect(auth.setUser).not.toHaveBeenCalled();
      expect(h.navigate).toHaveBeenCalledWith('/perfil');
    });

    it('accepts a name with only two letters, the shortest one the rules allow', async () => {
      h.api.updateProfile.mockResolvedValue({ ...USER, name: 'Jo' });
      await h.type(nameInput(), ' Jo ');

      await h.submit();

      expect(alerts()).toHaveLength(0);
      expect(h.api.updateProfile).toHaveBeenCalledWith({ name: 'Jo' });
    });

    it('asks for the name when it is empty or has a single letter, without calling the API', async () => {
      await h.type(nameInput(), '');
      await h.submit();
      expect(alerts()).toEqual(['Digite seu nome para salvar.']);
      expect(nameInput().getAttribute('aria-invalid')).toBe('true');
      expect(nameInput().getAttribute('aria-describedby')).toBe(h.$('[role="alert"]')!.id);

      await h.type(nameInput(), '  M ');
      await h.submit();
      expect(alerts()).toEqual(['Digite seu nome para salvar.']);
      expect(h.api.updateProfile).not.toHaveBeenCalled();
      expect(h.navigate).not.toHaveBeenCalled();
    });

    it('takes the name error away when the name is edited', async () => {
      await h.type(nameInput(), '');
      await h.submit();

      await h.type(nameInput(), 'M');

      expect(alerts()).toHaveLength(0);
    });

    it('does not send twice while the first request runs, and marks the button as busy', async () => {
      const pending = deferred<CurrentUser>();
      h.api.updateProfile.mockReturnValue(pending.promise);
      await h.type(nameInput(), 'Marina Lima');

      await h.submit();
      await h.submit();
      expect(save().getAttribute('aria-busy')).toBe('true');
      pending.resolve({ ...USER, name: 'Marina Lima' });
      await h.settle();

      expect(h.api.updateProfile).toHaveBeenCalledTimes(1);
      expect(save().getAttribute('aria-busy')).toBeNull();
    });

    it('says the name needs a check when the API refuses it, and keeps what was typed', async () => {
      h.api.updateProfile.mockRejectedValue(
        apiFailure(400, 'validation.failed', { errors: { Name: ['x'] } }),
      );
      await h.type(nameInput(), 'Marina 123');

      await h.submit();

      expect(alerts()).toEqual(['Confira o nome: use só letras, com pelo menos 2 caracteres.']);
      expect(nameInput().value).toBe('Marina 123');
      expect(auth.setUser).not.toHaveBeenCalled();
      expect(h.navigate).not.toHaveBeenCalled();
    });

    it.each([
      ['a connection failure', networkFailure()],
      ['a server error', apiFailure(500, 'internal.error')],
      ['a conflict', apiFailure(409, 'identity.profile.incomplete')],
    ])(
      'says it could not save on %s, keeps what was typed and lets the person try again',
      async (_cause, failure) => {
        h.api.updateProfile.mockRejectedValueOnce(failure);
        await h.type(nameInput(), 'Marina Lima');

        await h.submit();
        expect(alerts()).toEqual([
          'Não conseguimos salvar agora. Confira sua conexão e tente de novo.',
        ]);
        expect(nameInput().value).toBe('Marina Lima');
        expect(h.navigate).not.toHaveBeenCalled();

        h.api.updateProfile.mockResolvedValueOnce({ ...USER, name: 'Marina Lima' });
        await h.submit();
        expect(alerts()).toHaveLength(0);
        expect(h.navigate).toHaveBeenCalledWith('/perfil');
      },
    );
  });

  describe('when the user did not come', () => {
    beforeEach(() => render(null));

    it('says so, shows no form, and tries to read the user again', () => {
      expect(h.text()).toContain('Não deu para carregar seus dados agora.');
      expect(h.$('form')).toBeNull();
      expect(auth.loadUser).toHaveBeenCalledTimes(1);
    });

    it('still lets the person go back to the profile', () => {
      expect(h.$$('main a').map((a) => a.getAttribute('href'))).toEqual(['/perfil', '/perfil']);
    });
  });
});
