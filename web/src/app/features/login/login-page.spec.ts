import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import {
  apiFailure,
  CODE_SENT,
  deferred,
  LOGIN_KNOWN,
  LOGIN_NEW,
  networkFailure,
} from '../../../testing/auth-fakes';
import { fakeCountdownClock, Harness, renderPage } from '../../../testing/login-harness';
import { LoginMode } from '../../core/auth/login-mode';
import { LoginPage } from './login-page';

const PHONE_DIGITS = '47988887766';

describe('LoginPage', () => {
  let h: Harness<LoginPage>;

  const phoneInput = () => h.$<HTMLInputElement>('input[type="tel"]')!;
  const codeInput = () => h.$<HTMLInputElement>('input[autocomplete="one-time-code"]')!;
  const cta = () => h.$<HTMLButtonElement>('button[type="submit"]')!;
  const alerts = () =>
    h.$$('[role="alert"]').map((alert) => alert.textContent.replace(/\s+/g, ' ').trim());

  /** Do celular ao campo do código, com o código já pedido. */
  const toCodeStep = async (sent = CODE_SENT): Promise<void> => {
    h.api.requestCode.mockResolvedValueOnce(sent);
    await h.type(phoneInput(), PHONE_DIGITS);
    await h.submit();
  };

  beforeEach(async () => {
    fakeCountdownClock();
    h = await renderPage(LoginPage);
  });

  afterEach(() => {
    jest.useRealTimers();
    jest.restoreAllMocks();
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  describe('the phone step', () => {
    it('asks for the phone and says the code is six digits long', () => {
      expect(h.$('h1')?.textContent).toBe('Entre ou crie sua conta');
      expect(h.text()).toContain(
        'Digite seu celular. Enviaremos um código de 6 dígitos para confirmar que é você.',
      );
      expect(h.$('label')?.textContent).toBe('Celular');
      expect(h.text()).toContain('Só números, com DDD.');
      expect(cta().textContent.trim()).toBe('Receber código');
      expect(cta().disabled).toBe(false);
    });

    it('starts with the cursor in the phone field', () => {
      expect(document.activeElement).toBe(phoneInput());
    });

    it('formats the number as it is typed', async () => {
      await h.type(phoneInput(), '47988887766');

      expect(phoneInput().value).toBe('(47) 98888-7766');
    });

    it('shows the +55 prefix and the numeric-friendly attributes', () => {
      expect(h.$('.prefix')?.textContent).toBe('+55');
      expect(phoneInput().getAttribute('inputmode')).toBe('tel');
      expect(phoneInput().getAttribute('autocomplete')).toBe('tel-national');
    });

    it('links the terms and the privacy policy, opening them in a new tab so the number is not lost', () => {
      const [terms, privacy] = h.$$<HTMLAnchorElement>('p a');

      expect(terms.textContent.trim()).toBe('Termos de Uso');
      expect(terms.getAttribute('href')).toBe('/termos-de-uso');
      expect(privacy.textContent.trim()).toBe('Política de Privacidade');
      expect(privacy.getAttribute('href')).toBe('/politica-de-privacidade');
      for (const link of [terms, privacy]) {
        expect(link.target).toBe('_blank');
        expect(link.rel).toContain('noopener');
      }
    });

    it('tells the person that the phone stays protected (on the phone, where the side panel is not shown)', () => {
      expect(h.text()).toContain('Seu celular fica protegido');
      expect(h.text()).toContain('O profissional só vê o seu contato depois do pagamento.');
    });

    it('shows an alert, ties it to the field and calls nothing when the number is incomplete', async () => {
      await h.type(phoneInput(), '4798888');
      await h.submit();

      expect(alerts()).toEqual(['Confira o número: digite o DDD e os 9 dígitos do celular.']);
      expect(phoneInput().getAttribute('aria-invalid')).toBe('true');
      const alertId = h.$('[role="alert"]')!.id;
      expect(phoneInput().getAttribute('aria-describedby')).toBe(alertId);
      expect(h.text()).not.toContain('Só números, com DDD.');
      expect(h.api.requestCode).not.toHaveBeenCalled();
    });

    it('takes the alert away when the number is edited', async () => {
      await h.submit();
      expect(alerts()).toHaveLength(1);

      await h.type(phoneInput(), '4');

      expect(alerts()).toHaveLength(0);
      expect(phoneInput().getAttribute('aria-invalid')).toBeNull();
    });

    it('says the SMS could not be sent, and offers "Tentar de novo"', async () => {
      h.api.requestCode.mockRejectedValueOnce(networkFailure());
      await h.type(phoneInput(), PHONE_DIGITS);
      await h.submit();

      expect(alerts()).toEqual([
        'Não conseguimos enviar o SMS agora. Confira sua conexão e tente de novo.',
      ]);
      expect(cta().textContent.trim()).toBe('Tentar de novo');
      expect(phoneInput().value).toBe('(47) 98888-7766');
    });

    it('says the code sending is unavailable when the SMS limit was reached, and offers "Tentar de novo"', async () => {
      h.api.requestCode.mockRejectedValueOnce(apiFailure(503, 'identity.sms.limit_reached'));
      await h.type(phoneInput(), PHONE_DIGITS);
      await h.submit();

      expect(alerts()).toEqual([
        'O envio de códigos está indisponível por enquanto. Tente de novo mais tarde.',
      ]);
      expect(cta().textContent.trim()).toBe('Tentar de novo');
      expect(phoneInput().value).toBe('(47) 98888-7766');
    });

    it('sends the SMS request when the button is pressed', async () => {
      h.api.requestCode.mockResolvedValueOnce(CODE_SENT);
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.click(cta());

      expect(h.api.requestCode).toHaveBeenCalledWith(PHONE_DIGITS);
    });

    it('marks the button as busy while the request runs', async () => {
      let finish: (value: typeof CODE_SENT) => void = () => undefined;
      h.api.requestCode.mockReturnValueOnce(
        new Promise((resolve) => {
          finish = resolve;
        }),
      );
      await h.type(phoneInput(), PHONE_DIGITS);
      await h.submit();

      expect(cta().getAttribute('aria-busy')).toBe('true');

      finish(CODE_SENT);
      await h.settle();
      expect(h.$('h1')?.textContent).toBe('Digite o código');
    });
  });

  describe('where the phone is enough (only in development)', () => {
    beforeEach(async () => {
      h.api.loginMode.mockResolvedValue({ codeRequired: false });
      await TestBed.inject(LoginMode).load();
      await h.settle();
    });

    it('offers "Entrar", without a word about codes', () => {
      expect(h.$('h1')?.textContent).toBe('Entre ou crie sua conta');
      expect(h.text()).toContain('Digite seu celular para entrar ou criar sua conta.');
      expect(h.text()).not.toContain('código');
      expect(cta().textContent.trim()).toBe('Entrar');
    });

    it('keeps "Entrar" off until the whole phone is typed', async () => {
      expect(cta().disabled).toBe(true);

      await h.type(phoneInput(), '4798888776');
      expect(cta().disabled).toBe(true);
      expect(alerts()).toHaveLength(0);

      await h.type(phoneInput(), PHONE_DIGITS);
      expect(cta().disabled).toBe(false);

      await h.type(phoneInput(), '4798');
      expect(cta().disabled).toBe(true);
    });

    it('says what is wrong with a complete number that is not a mobile, since the button stays off', async () => {
      await h.type(phoneInput(), '47333345555');

      expect(alerts()).toEqual(['Confira o número: digite o DDD e os 9 dígitos do celular.']);
      expect(cta().disabled).toBe(true);
      expect(cta().textContent.trim()).toBe('Entrar');
    });

    it('enters at once: no code is asked for and the person lands on the home page', async () => {
      h.api.enterDirectly.mockResolvedValueOnce(LOGIN_KNOWN);
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.click(cta());

      expect(h.api.enterDirectly).toHaveBeenCalledWith(PHONE_DIGITS);
      expect(h.api.requestCode).not.toHaveBeenCalled();
      expect(h.signIn).toHaveBeenCalledWith(LOGIN_KNOWN);
      expect(h.navigate).toHaveBeenCalledWith('/');
    });

    it('takes a new phone to the signup page', async () => {
      h.api.enterDirectly.mockResolvedValueOnce(LOGIN_NEW);
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.submit();

      expect(h.navigate).toHaveBeenCalledWith('/cadastro');
    });

    it('sends the code to an Admin, who goes on to the code step', async () => {
      h.api.enterDirectly.mockRejectedValueOnce(apiFailure(409, 'identity.login.code_required'));
      h.api.requestCode.mockResolvedValueOnce(CODE_SENT);
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.submit();

      expect(h.api.requestCode).toHaveBeenCalledWith(PHONE_DIGITS);
      expect(h.$('h1')?.textContent).toBe('Digite o código');
      expect(h.signIn).not.toHaveBeenCalled();
    });

    it('says it could not enter, and offers "Tentar de novo"', async () => {
      h.api.enterDirectly.mockRejectedValueOnce(networkFailure());
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.submit();

      expect(alerts()).toEqual([
        'Não conseguimos entrar agora. Confira sua conexão e tente de novo.',
      ]);
      expect(cta().textContent.trim()).toBe('Tentar de novo');
      expect(cta().disabled).toBe(false);
      expect(phoneInput().value).toBe('(47) 98888-7766');
    });

    it('points at the number when the server refuses it', async () => {
      h.api.enterDirectly.mockRejectedValueOnce(apiFailure(400, 'validation'));
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.submit();

      expect(alerts()).toEqual(['Confira o número: digite o DDD e os 9 dígitos do celular.']);
    });

    it('shows the pause when there were too many tries from this address', async () => {
      h.api.enterDirectly.mockRejectedValueOnce(
        apiFailure(429, 'http.rate_limited', { retryAfterSeconds: 30 }),
      );
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.submit();

      expect(h.$('h1')?.textContent).toBe('Muitas tentativas');
      expect(h.text()).toContain('0:30');
    });

    it('enters only once when the button is pressed twice', async () => {
      const entering = deferred<typeof LOGIN_KNOWN>();
      h.api.enterDirectly.mockReturnValue(entering.promise);
      await h.type(phoneInput(), PHONE_DIGITS);

      await h.submit();
      expect(cta().getAttribute('aria-busy')).toBe('true');
      await h.submit();
      entering.resolve(LOGIN_KNOWN);
      await h.settle();

      expect(h.api.enterDirectly).toHaveBeenCalledTimes(1);
    });
  });

  describe('the code step', () => {
    beforeEach(async () => {
      await toCodeStep();
    });

    it('says an SMS was sent to the masked number', () => {
      expect(h.$('h1')?.textContent).toBe('Digite o código');
      expect(h.text()).toContain('Enviamos um SMS com o código para (47) 9****-7766.');
      expect(h.$('h1 + p b')?.textContent).toBe('(47) 9****-7766');
    });

    it('puts the cursor in the code field and keeps "Confirmar" off until the six digits are in', async () => {
      expect(document.activeElement).toBe(codeInput());
      expect(cta().textContent.trim()).toBe('Confirmar');
      expect(cta().disabled).toBe(true);

      await h.type(codeInput(), '48271');
      expect(cta().disabled).toBe(true);
    });

    it('shows the typed digits in the boxes', async () => {
      await h.type(codeInput(), '482');

      expect(h.$$('.box').map((box) => box.textContent.trim())).toEqual([
        '4',
        '8',
        '2',
        '',
        '',
        '',
      ]);
    });

    it('counts down the wait for a new code', async () => {
      expect(h.text()).toContain('Reenviar código em 1:00');

      jest.advanceTimersByTime(18_000);
      await h.settle();

      expect(h.text()).toContain('Reenviar código em 0:42');
    });

    it('confirms the code by itself on the sixth digit and leaves for the home page', async () => {
      h.api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

      await h.type(codeInput(), '482719');

      expect(h.api.verifyCode).toHaveBeenCalledWith(PHONE_DIGITS, '482719');
      expect(h.signIn).toHaveBeenCalledWith(LOGIN_KNOWN);
      expect(h.navigate).toHaveBeenCalledWith('/');
    });

    it('leaves for the signup page when the profile is not complete', async () => {
      h.api.verifyCode.mockResolvedValue(LOGIN_NEW);

      await h.type(codeInput(), '123456');

      expect(h.navigate).toHaveBeenCalledWith('/cadastro');
    });

    it('shows the attempts left on a wrong code and marks every box', async () => {
      h.api.verifyCode.mockRejectedValue(
        apiFailure(400, 'identity.code.rejected', { attemptsLeft: 2 }),
      );

      await h.type(codeInput(), '482719');

      expect(alerts()).toEqual(['Código incorreto. Você ainda tem 2 tentativas.']);
      expect(h.$$('.box').every((box) => box.classList.contains('error'))).toBe(true);
      expect(codeInput().getAttribute('aria-invalid')).toBe('true');
      expect(codeInput().getAttribute('aria-describedby')).toBe(h.$('[role="alert"]')!.id);
      expect(cta().disabled).toBe(false);
    });

    it('uses the singular for the last attempt', async () => {
      h.api.verifyCode.mockRejectedValue(
        apiFailure(400, 'identity.code.rejected', { attemptsLeft: 1 }),
      );

      await h.type(codeInput(), '482719');

      expect(alerts()).toEqual(['Código incorreto. Você ainda tem 1 tentativa.']);
    });

    it('takes the error away when the code is edited', async () => {
      h.api.verifyCode.mockRejectedValue(
        apiFailure(400, 'identity.code.rejected', { attemptsLeft: 2 }),
      );
      await h.type(codeInput(), '482719');

      await h.type(codeInput(), '48271');

      expect(alerts()).toHaveLength(0);
      expect(h.$$('.box').some((box) => box.classList.contains('error'))).toBe(false);
    });

    it('does not spend another attempt when "Confirmar" is pressed for the same wrong code', async () => {
      h.api.verifyCode.mockRejectedValue(
        apiFailure(400, 'identity.code.rejected', { attemptsLeft: 2 }),
      );
      await h.type(codeInput(), '482719');
      h.api.verifyCode.mockClear();

      await h.submit();

      expect(h.api.verifyCode).not.toHaveBeenCalled();
      expect(codeInput().value).toBe('');
      expect(document.activeElement).toBe(codeInput());
    });

    it('says it could not confirm when the connection fails', async () => {
      h.api.verifyCode.mockRejectedValue(networkFailure());

      await h.type(codeInput(), '482719');

      expect(alerts()).toEqual([
        'Não conseguimos confirmar o código agora. Confira sua conexão e tente de novo.',
      ]);
      expect(h.$$('.box').some((box) => box.classList.contains('error'))).toBe(false);
    });

    it('goes back to the phone with the number filled in (the back button and "Alterar número")', async () => {
      const changeButtons = h
        .$$<HTMLButtonElement>('button')
        .filter((b) => b.textContent.trim() === 'Alterar número');
      expect(changeButtons).toHaveLength(2);

      await h.click(changeButtons[0]);

      expect(h.$('h1')?.textContent).toBe('Entre ou crie sua conta');
      expect(phoneInput().value).toBe('(47) 98888-7766');
    });

    it('goes back to the phone with the round back button of the mobile top', async () => {
      await h.click(h.$('button[aria-label="Voltar"]'));

      expect(h.$('h1')?.textContent).toBe('Entre ou crie sua conta');
    });

    describe('asking for a new code', () => {
      it('offers the button only when the wait is over', async () => {
        expect(
          h.$$('button').some((button) => button.textContent.trim() === 'Reenviar código'),
        ).toBe(false);

        jest.advanceTimersByTime(60_000);
        await h.settle();

        const resend = h
          .$$('button')
          .find((button) => button.textContent.trim() === 'Reenviar código');
        expect(resend).toBeDefined();
        expect(h.text()).not.toContain('Reenviar código em');
      });

      it('sends it, shows the yellow notice and says how many requests are left', async () => {
        jest.advanceTimersByTime(60_000);
        await h.settle();
        h.api.requestCode.mockResolvedValueOnce({
          maskedPhone: '(47) 9****-7766',
          resendAfterSeconds: 60,
          requestsLeft: 2,
        });

        await h.click(
          h.$$('button').find((button) => button.textContent.trim() === 'Reenviar código')!,
        );

        expect(h.$('[role="status"]')?.textContent.trim()).toBe(
          'Enviamos um novo código para (47) 9****-7766.',
        );
        expect(h.text()).toContain('Você pode pedir mais 2 códigos nesta hora.');
        expect(h.text()).toContain('Reenviar código em 1:00');
        expect(codeInput().value).toBe('');
      });

      it('says the code sending is unavailable when the resend meets the SMS limit, staying on the code step', async () => {
        jest.advanceTimersByTime(60_000);
        await h.settle();
        h.api.requestCode.mockRejectedValueOnce(apiFailure(503, 'identity.sms.busy'));

        await h.click(
          h.$$('button').find((button) => button.textContent.trim() === 'Reenviar código')!,
        );

        expect(h.$('[role="alert"]')?.textContent.trim()).toBe(
          'O envio de códigos está indisponível por enquanto. Tente de novo mais tarde.',
        );
        expect(h.text()).toContain('Enviamos um SMS com o código para');
      });

      it.each([
        [1, 'Você pode pedir mais 1 código nesta hora.'],
        [0, 'Você não pode pedir mais códigos nesta hora.'],
      ])('with %i request(s) left, says "%s"', async (left, sentence) => {
        jest.advanceTimersByTime(60_000);
        await h.settle();
        h.api.requestCode.mockResolvedValueOnce({
          maskedPhone: '(47) 9****-7766',
          resendAfterSeconds: 60,
          requestsLeft: left,
        });

        await h.click(
          h.$$('button').find((button) => button.textContent.trim() === 'Reenviar código')!,
        );

        expect(h.text()).toContain(sentence);
      });
    });

    describe('an expired code', () => {
      beforeEach(async () => {
        h.api.verifyCode.mockRejectedValue(apiFailure(400, 'identity.code.expired'));
        await h.type(codeInput(), '111111');
      });

      it('says so, turns the boxes pale and offers "Enviar novo código"', () => {
        expect(alerts()).toEqual(['Esse código expirou. Peça um novo para continuar.']);
        expect(h.text()).toContain('Por segurança, cada código vale por pouco tempo.');
        expect(h.$$('.box').every((box) => box.classList.contains('expired'))).toBe(true);
        expect(codeInput().disabled).toBe(true);
        expect(cta().textContent.trim()).toBe('Enviar novo código');
        expect(cta().disabled).toBe(false);
        expect(h.text()).not.toContain('Reenviar código');
      });

      it('sends a new code when the button is pressed', async () => {
        h.api.requestCode.mockResolvedValueOnce({
          maskedPhone: '(47) 9****-7766',
          resendAfterSeconds: 60,
          requestsLeft: 1,
        });

        await h.click(cta());

        expect(h.api.requestCode).toHaveBeenCalledTimes(2);
        expect(alerts()).toHaveLength(0);
        expect(cta().textContent.trim()).toBe('Confirmar');
        expect(h.$('[role="status"]')).not.toBeNull();
        expect(codeInput().disabled).toBe(false);
      });
    });
  });

  describe('the block screen', () => {
    const block = async (
      failure = apiFailure(429, 'identity.login.locked', { retryAfterSeconds: 892 }),
    ) => {
      h.api.requestCode.mockResolvedValueOnce(CODE_SENT);
      await h.type(phoneInput(), PHONE_DIGITS);
      await h.submit();
      h.api.verifyCode.mockRejectedValue(failure);
      await h.type(codeInput(), '000000');
    };

    it('says the number is paused and counts the wait down', async () => {
      await block();

      expect(h.$('h1')?.textContent).toBe('Muitas tentativas');
      expect(h.text()).toContain(
        'Por segurança, pausamos o envio de códigos para este número. Você poderá tentar de novo em alguns minutos.',
      );
      expect(h.text()).toContain('Tente de novo em');
      expect(h.$('[role="timer"]')?.textContent.trim()).toBe('14:52');

      jest.advanceTimersByTime(12_000);
      await h.settle();
      expect(h.$('[role="timer"]')?.textContent.trim()).toBe('14:40');
    });

    it('says the address is the one making too many requests when that is the case', async () => {
      await block(apiFailure(429, 'http.rate_limited', { retryAfterSeconds: 90 }));

      expect(h.text()).toContain(
        'Muitos pedidos deste endereço em pouco tempo. Tente de novo em instantes.',
      );
      expect(h.$('[role="timer"]')?.textContent.trim()).toBe('1:30');
    });

    it('offers "Voltar ao início" and the support e-mail while the wait lasts', async () => {
      await block();

      const home = h
        .$$<HTMLAnchorElement>('a')
        .find((a) => a.textContent.trim() === 'Voltar ao início');
      const support = h
        .$$<HTMLAnchorElement>('a')
        .find((a) => a.textContent.includes('Fale com o suporte'));
      expect(home?.getAttribute('href')).toBe('/');
      expect(support?.getAttribute('href')).toBe('mailto:suporte@zelafy.com');
      expect(h.text()).not.toContain('Tentar de novo');
    });

    it('offers "Tentar de novo" when the wait is over, and goes back to the phone', async () => {
      await block(apiFailure(429, 'identity.login.locked', { retryAfterSeconds: 3 }));

      jest.advanceTimersByTime(3_000);
      await h.settle();

      expect(h.$('[role="timer"]')?.textContent.trim()).toBe('0:00');
      const again = h
        .$$('button')
        .find((button) => button.textContent.trim() === 'Tentar de novo')!;
      await h.click(again);
      expect(h.$('h1')?.textContent).toBe('Entre ou crie sua conta');
      expect(phoneInput().value).toBe('(47) 98888-7766');
    });
  });
});
