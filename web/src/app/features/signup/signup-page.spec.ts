import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import {
  apiFailure,
  deferred,
  networkFailure,
  PROFILE_COMPLETED,
} from '../../../testing/auth-fakes';
import { Harness, renderPage } from '../../../testing/login-harness';
import { Router } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { SignupPage } from './signup-page';

describe('SignupPage', () => {
  let h: Harness<SignupPage>;
  let completeProfile: jest.Mock<(completed: unknown) => void>;
  let loadUser: jest.Mock<() => Promise<boolean>>;

  const nameInput = () => h.$<HTMLInputElement>('input[autocomplete="name"]')!;
  const radios = () => h.$$<HTMLButtonElement>('button[role="radio"]');
  const cta = () => h.$<HTMLButtonElement>('button[type="submit"]')!;
  const alerts = () =>
    h.$$('[role="alert"]').map((alert) => alert.textContent.replace(/\s+/g, ' ').trim());

  beforeEach(async () => {
    completeProfile = jest.fn<(completed: unknown) => void>();
    loadUser = jest.fn<() => Promise<boolean>>().mockResolvedValue(true);
    h = await renderPage(SignupPage, [
      { provide: AuthStore, useValue: { signIn: jest.fn(), completeProfile, loadUser } },
    ]);
  });

  afterEach(() => {
    jest.restoreAllMocks();
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  it('confirms the phone, asks for the name and for how the person will use Zelafy', () => {
    expect(h.text()).toContain('Celular confirmado');
    expect(h.$('h1')?.textContent).toBe('Complete seu cadastro');
    expect(h.text()).toContain(
      'Falta pouco. Diga como podemos te chamar e como você vai usar o Zelafy.',
    );
    expect(h.$('label')?.textContent).toBe('Nome completo');
    expect(nameInput().getAttribute('placeholder')).toBe('Nome e sobrenome');
    expect(nameInput().getAttribute('maxlength')).toBe('80');
    expect(h.$('[role="radiogroup"]')).not.toBeNull();
    expect(cta().textContent.trim()).toBe('Continuar');
  });

  it('starts with the cursor in the name field', () => {
    expect(document.activeElement).toBe(nameInput());
  });

  it('offers the two ways of starting, with "contratar" chosen', () => {
    const texts = radios().map((radio) => [
      radio.querySelector('.title')?.textContent,
      radio.querySelector('.description')?.textContent,
    ]);
    expect(texts).toEqual([
      ['Quero contratar serviços', 'Peça orçamentos e pague com proteção.'],
      ['Quero oferecer serviços', 'Receba pedidos de clientes perto de você.'],
    ]);
    expect(radios().map((radio) => radio.getAttribute('aria-checked'))).toEqual(['true', 'false']);
  });

  it('asks for the name when it is empty or has a single letter, without calling the API', async () => {
    await h.submit();
    expect(alerts()).toEqual(['Digite seu nome para continuar.']);
    expect(nameInput().getAttribute('aria-invalid')).toBe('true');
    expect(nameInput().getAttribute('aria-describedby')).toBe(h.$('[role="alert"]')!.id);

    await h.type(nameInput(), '   M  ');
    await h.submit();
    expect(alerts()).toEqual(['Digite seu nome para continuar.']);
    expect(h.api.completeProfile).not.toHaveBeenCalled();
  });

  it('takes the name error away when the name is edited', async () => {
    await h.submit();

    await h.type(nameInput(), 'M');

    expect(alerts()).toHaveLength(0);
  });

  it('sends the trimmed name and the chosen role, then goes to the home page', async () => {
    h.api.completeProfile.mockResolvedValue(PROFILE_COMPLETED);
    await h.type(nameInput(), '  Marina Souza ');
    await h.click(radios()[1]);

    await h.submit();

    expect(h.api.completeProfile).toHaveBeenCalledWith({
      name: 'Marina Souza',
      role: 'professional',
    });
    expect(completeProfile).toHaveBeenCalledWith(PROFILE_COMPLETED);
    expect(h.navigate).toHaveBeenCalledWith('/');
  });

  describe('when the signup page was opened with a place to return to ("voltar")', () => {
    const openedAt = (url: string): void => {
      jest.spyOn(TestBed.inject(Router), 'url', 'get').mockReturnValue(url);
    };

    it('goes there, and not to the home page, when the registration is done', async () => {
      openedAt('/cadastro?voltar=%2Fatender');
      h.api.completeProfile.mockResolvedValue(PROFILE_COMPLETED);
      await h.type(nameInput(), 'Marina Souza');

      await h.submit();

      expect(h.navigate).toHaveBeenCalledTimes(1);
      expect(h.navigate).toHaveBeenCalledWith('/atender');
    });

    it('goes there also when the registration was already complete (another tab or device)', async () => {
      openedAt('/cadastro?voltar=%2Fatender');
      h.api.completeProfile.mockRejectedValue(
        apiFailure(409, 'identity.profile.already_completed'),
      );
      await h.type(nameInput(), 'Marina Souza');

      await h.submit();

      expect(h.navigate).toHaveBeenCalledWith('/atender');
    });

    it.each([
      ['another site', '/cadastro?voltar=https%3A%2F%2Foutro.site'],
      ['a protocol-relative address', '/cadastro?voltar=%2F%2Foutro.site'],
      ['nothing', '/cadastro?voltar='],
      ['another parameter', '/cadastro?destino=%2Fatender'],
    ])('ignores %s and goes to the home page', async (_name, url) => {
      openedAt(url);
      h.api.completeProfile.mockResolvedValue(PROFILE_COMPLETED);
      await h.type(nameInput(), 'Marina Souza');

      await h.submit();

      expect(h.navigate).toHaveBeenCalledTimes(1);
      expect(h.navigate).toHaveBeenCalledWith('/');
    });
  });

  it('sends the client role when the person did not change the choice', async () => {
    h.api.completeProfile.mockResolvedValue(PROFILE_COMPLETED);
    await h.type(nameInput(), 'Marina Souza');

    await h.click(cta());

    expect(h.api.completeProfile).toHaveBeenCalledWith({ name: 'Marina Souza', role: 'client' });
  });

  it('does not send twice while the first request runs, and marks the button as busy', async () => {
    const pending = deferred<typeof PROFILE_COMPLETED>();
    h.api.completeProfile.mockReturnValue(pending.promise);
    await h.type(nameInput(), 'Marina Souza');

    await h.submit();
    await h.submit();
    expect(cta().getAttribute('aria-busy')).toBe('true');
    pending.resolve(PROFILE_COMPLETED);
    await h.settle();

    expect(h.api.completeProfile).toHaveBeenCalledTimes(1);
  });

  it('says the name needs a check when the API refuses it', async () => {
    h.api.completeProfile.mockRejectedValue(
      apiFailure(400, 'validation.failed', { errors: { Name: ['x'] } }),
    );
    await h.type(nameInput(), 'Marina 123');

    await h.submit();

    expect(alerts()).toEqual(['Confira o nome: use só letras, com pelo menos 2 caracteres.']);
    expect(h.navigate).not.toHaveBeenCalled();
  });

  it('says the registration could not be finished on a connection failure, and lets the person try again', async () => {
    h.api.completeProfile.mockRejectedValueOnce(networkFailure());
    await h.type(nameInput(), 'Marina Souza');

    await h.submit();
    expect(alerts()).toEqual([
      'Não conseguimos concluir o cadastro agora. Confira sua conexão e tente de novo.',
    ]);
    expect(h.navigate).not.toHaveBeenCalled();

    h.api.completeProfile.mockResolvedValueOnce(PROFILE_COMPLETED);
    await h.submit();
    expect(alerts()).toHaveLength(0);
    expect(h.navigate).toHaveBeenCalledWith('/');
  });

  it('also says it on a server error', async () => {
    h.api.completeProfile.mockRejectedValue(apiFailure(500, 'internal.error'));
    await h.type(nameInput(), 'Marina Souza');

    await h.submit();

    expect(alerts()).toHaveLength(1);
    expect(h.text()).toContain('Não conseguimos concluir o cadastro agora.');
  });

  it('just goes on when the registration was already complete (another tab or device)', async () => {
    h.api.completeProfile.mockRejectedValue(apiFailure(409, 'identity.profile.already_completed'));
    await h.type(nameInput(), 'Marina Souza');

    await h.submit();

    expect(loadUser).toHaveBeenCalledTimes(1);
    expect(h.navigate).toHaveBeenCalledWith('/');
    expect(alerts()).toHaveLength(0);
  });

  it('does not blame the name when the API refuses the role', async () => {
    h.api.completeProfile.mockRejectedValue(apiFailure(400, 'identity.role.invalid'));
    await h.type(nameInput(), 'Marina Souza');

    await h.submit();

    expect(h.text()).toContain('Não conseguimos concluir o cadastro agora.');
    expect(h.text()).not.toContain('Confira o nome');
  });
});
