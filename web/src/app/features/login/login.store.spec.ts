import { jest } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import {
  apiFailure,
  ApiMock,
  CODE_SENT,
  createApiMock,
  deferred,
  LOGIN_KNOWN,
  LOGIN_NEW,
  networkFailure,
} from '../../../testing/auth-fakes';
import { AuthApi } from '../../core/auth/auth.api';
import { CodeSent } from '../../core/auth/auth.models';
import { AuthStore } from '../../core/auth/auth.store';
import { LoginStore } from './login.store';

const PHONE = '(47) 98888-7766';
const DIGITS = '47988887766';

describe('LoginStore', () => {
  let api: ApiMock;
  let signIn: jest.Mock<(login: unknown) => Promise<void>>;
  let navigate: jest.SpiedFunction<Router['navigateByUrl']>;
  let store: InstanceType<typeof LoginStore>;

  /** Preenche o celular e pede o código: deixa o store na etapa do código. */
  const toCodeStep = async (sent: CodeSent = CODE_SENT): Promise<void> => {
    api.requestCode.mockResolvedValueOnce(sent);
    store.setPhone(PHONE);
    await store.submitPhone();
  };

  /**
   * Deixa as promessas terminarem SEM andar o relógio falso. Não usar `runAllTimersAsync`: ele faz a
   * contagem inteira andar tique a tique, com uma espera de verdade por tique (892 tiques no bloqueio de
   * 892 s), e no Windows isso passa do limite de 5 s do teste.
   */
  const settle = (): Promise<void> => jest.advanceTimersByTimeAsync(0);

  beforeEach(() => {
    jest.useFakeTimers();
    api = createApiMock();
    signIn = jest.fn<(login: unknown) => Promise<void>>().mockResolvedValue(undefined);
    TestBed.configureTestingModule({
      providers: [
        LoginStore,
        provideRouter([]),
        { provide: AuthApi, useValue: api },
        { provide: AuthStore, useValue: { signIn } },
      ],
    });
    navigate = jest.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    store = TestBed.inject(LoginStore);
  });

  afterEach(() => {
    jest.useRealTimers();
    jest.restoreAllMocks();
  });

  it('starts on the phone step, with nothing filled', () => {
    expect(store.step()).toBe('phone');
    expect(store.phone()).toBe('');
    expect(store.phoneProblem()).toBeNull();
    expect(store.busy()).toBe(false);
    expect(store.confirmReady()).toBe(false);
  });

  describe('the phone', () => {
    it('keeps what is typed and the digits apart', () => {
      store.setPhone(PHONE);

      expect(store.phone()).toBe(PHONE);
      expect(store.digits()).toBe(DIGITS);
    });

    it.each([
      ['empty', ''],
      ['too short', '(47) 98888-776'],
      ['a landline', '(47) 38888-7766'],
    ])('refuses a number that is %s, without calling the API', async (_name, phone) => {
      store.setPhone(phone);

      await store.submitPhone();

      expect(store.phoneProblem()).toBe('invalid');
      expect(api.requestCode).not.toHaveBeenCalled();
      expect(store.step()).toBe('phone');
    });

    it('clears the problem as soon as the number is edited', async () => {
      await store.submitPhone();
      expect(store.phoneProblem()).toBe('invalid');

      store.setPhone('(4');

      expect(store.phoneProblem()).toBeNull();
    });

    it('asks for the code with the digits only', async () => {
      await toCodeStep();

      expect(api.requestCode).toHaveBeenCalledWith(DIGITS);
    });

    it('goes to the code step with the masked phone and the wait for a new code', async () => {
      await toCodeStep({ maskedPhone: '(47) 9****-7766', resendAfterSeconds: 42, requestsLeft: 2 });

      expect(store.step()).toBe('code');
      expect(store.maskedPhone()).toBe('(47) 9****-7766');
      expect(store.resend.remaining()).toBe(42);
      expect(store.waitingToResend()).toBe(true);
      expect(store.resent()).toBe(false);
      expect(store.requestsLeft()).toBeNull();
      expect(store.busy()).toBe(false);
    });

    it('asks the screen to focus the code field', async () => {
      const before = store.focusTick();

      await toCodeStep();

      expect(store.focusTick()).toBeGreaterThan(before);
    });

    it('ignores a second submit while the first is still running', async () => {
      const pending = deferred<CodeSent>();
      api.requestCode.mockReturnValue(pending.promise);
      store.setPhone(PHONE);

      const first = store.submitPhone();
      const second = store.submitPhone();
      pending.resolve(CODE_SENT);
      await Promise.all([first, second]);

      expect(api.requestCode).toHaveBeenCalledTimes(1);
    });

    it('shows that it is busy while the request runs', async () => {
      const pending = deferred<CodeSent>();
      api.requestCode.mockReturnValue(pending.promise);
      store.setPhone(PHONE);

      const submit = store.submitPhone();
      expect(store.busy()).toBe(true);
      pending.resolve(CODE_SENT);
      await submit;

      expect(store.busy()).toBe(false);
    });

    it.each([
      ['the hourly or daily limit', 'identity.sms.limit_reached'],
      ['a busy sender', 'identity.sms.busy'],
    ])(
      'says the SMS is unavailable (and not a connection problem) on %s, and lets the person try again',
      async (_name, code) => {
        api.requestCode.mockRejectedValueOnce(apiFailure(503, code, { retryAfterSeconds: 3000 }));
        store.setPhone(PHONE);

        await store.submitPhone();

        expect(store.phoneProblem()).toBe('sms-unavailable');
        expect(store.step()).toBe('phone');
        expect(store.phone()).toBe(PHONE);
        expect(store.busy()).toBe(false);

        api.requestCode.mockResolvedValueOnce(CODE_SENT);
        await store.submitPhone();
        expect(store.step()).toBe('code');
        expect(store.phoneProblem()).toBeNull();
      },
    );

    it('keeps saying the SMS could not be sent for a 503 that is not the SMS limit', async () => {
      api.requestCode.mockRejectedValueOnce(apiFailure(503, 'http.503'));
      store.setPhone(PHONE);

      await store.submitPhone();

      expect(store.phoneProblem()).toBe('send-failed');
    });

    it('says the number is invalid when the API refuses it (400)', async () => {
      api.requestCode.mockRejectedValue(
        apiFailure(400, 'validation.failed', { errors: { Phone: ['x'] } }),
      );
      store.setPhone(PHONE);

      await store.submitPhone();

      expect(store.phoneProblem()).toBe('invalid');
      expect(store.step()).toBe('phone');
    });

    it.each([
      ['a server error', apiFailure(500, 'internal.error')],
      ['no network', networkFailure()],
    ])(
      'says the SMS could not be sent on %s, and lets the person try again',
      async (_name, failure) => {
        api.requestCode.mockRejectedValueOnce(failure);
        store.setPhone(PHONE);

        await store.submitPhone();
        expect(store.phoneProblem()).toBe('send-failed');
        expect(store.step()).toBe('phone');
        expect(store.phone()).toBe(PHONE);

        api.requestCode.mockResolvedValueOnce(CODE_SENT);
        await store.submitPhone();
        expect(store.step()).toBe('code');
        expect(store.phoneProblem()).toBeNull();
      },
    );

    it('goes to the code step with the time that is left when a code was just sent (wait_to_resend)', async () => {
      api.requestCode.mockRejectedValue(
        apiFailure(429, 'identity.code.wait_to_resend', { retryAfterSeconds: 37 }),
      );
      store.setPhone(PHONE);

      await store.submitPhone();

      expect(store.step()).toBe('code');
      expect(store.maskedPhone()).toBe('(47) 9****-7766');
      expect(store.resend.remaining()).toBe(37);
      expect(store.resent()).toBe(false);
    });

    it('uses a minute when the API forgets to say how long to wait', async () => {
      api.requestCode.mockRejectedValue(apiFailure(429, 'identity.code.wait_to_resend'));
      store.setPhone(PHONE);

      await store.submitPhone();

      expect(store.resend.remaining()).toBe(60);
    });

    it.each([
      ['too many requests', 'identity.code.too_many_requests', 'attempts'],
      ['a locked number', 'identity.login.locked', 'attempts'],
      ['too many requests from this address', 'http.rate_limited', 'address'],
    ])('shows the block screen for %s, with the wait from the API', async (_name, code, reason) => {
      api.requestCode.mockRejectedValue(apiFailure(429, code, { retryAfterSeconds: 892 }));
      store.setPhone(PHONE);

      await store.submitPhone();

      expect(store.step()).toBe('blocked');
      expect(store.block()).toBe(reason);
      expect(store.blockWait.remaining()).toBe(892);
    });
  });

  describe('the code', () => {
    beforeEach(async () => {
      await toCodeStep();
    });

    it('keeps the digits and does not confirm before the sixth one', () => {
      store.setCode('48271');

      expect(store.code()).toBe('48271');
      expect(api.verifyCode).not.toHaveBeenCalled();
      expect(store.confirmReady()).toBe(false);
    });

    it('confirms by itself when the sixth digit arrives, with the phone digits and the code', async () => {
      api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

      store.setCode('482719');
      await settle();

      expect(api.verifyCode).toHaveBeenCalledWith(DIGITS, '482719');
      expect(store.confirmReady()).toBe(true);
    });

    it('opens the session and goes to the home page when the profile is complete', async () => {
      api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

      store.setCode('482719');
      await settle();

      expect(signIn).toHaveBeenCalledWith(LOGIN_KNOWN);
      expect(navigate).toHaveBeenCalledWith('/');
    });

    describe('when the sign-in page was opened with a place to return to ("voltar")', () => {
      const openedAt = (url: string): void => {
        jest.spyOn(TestBed.inject(Router), 'url', 'get').mockReturnValue(url);
      };

      it('returns to that place when the profile is complete', async () => {
        openedAt('/entrar?voltar=%2Fadmin');
        api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

        store.setCode('482719');
        await settle();

        expect(navigate).toHaveBeenCalledTimes(1);
        expect(navigate).toHaveBeenCalledWith('/admin');
      });

      it('still goes to the signup page first when the profile is not complete, and keeps the place to return to', async () => {
        openedAt('/entrar?voltar=%2Fatender');
        api.verifyCode.mockResolvedValue(LOGIN_NEW);

        store.setCode('123456');
        await settle();

        expect(navigate).toHaveBeenCalledTimes(1);
        expect(navigate).toHaveBeenCalledWith('/cadastro?voltar=%2Fatender');
      });

      it('does not pass on a place to return to that is not from here when the profile is not complete', async () => {
        openedAt('/entrar?voltar=https%3A%2F%2Foutro.site');
        api.verifyCode.mockResolvedValue(LOGIN_NEW);

        store.setCode('123456');
        await settle();

        expect(navigate).toHaveBeenCalledTimes(1);
        expect(navigate).toHaveBeenCalledWith('/cadastro');
      });

      it.each([
        ['another site', '/entrar?voltar=https%3A%2F%2Foutro.site'],
        ['a protocol-relative address', '/entrar?voltar=%2F%2Foutro.site'],
        ['a backslash', '/entrar?voltar=%2F%5Coutro.site'],
        ['a script', '/entrar?voltar=javascript%3Aalert(1)'],
        ['nothing', '/entrar?voltar='],
        ['another parameter', '/entrar?destino=%2Fadmin'],
      ])('ignores %s and goes to the home page', async (_name, url) => {
        openedAt(url);
        api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

        store.setCode('482719');
        await settle();

        expect(navigate).toHaveBeenCalledTimes(1);
        expect(navigate).toHaveBeenCalledWith('/');
      });
    });

    it('goes to the signup page when the profile is not complete', async () => {
      api.verifyCode.mockResolvedValue(LOGIN_NEW);

      store.setCode('123456');
      await settle();

      expect(signIn).toHaveBeenCalledWith(LOGIN_NEW);
      expect(navigate).toHaveBeenCalledWith('/cadastro');
    });

    it('opens the session before it leaves the page', async () => {
      const order: string[] = [];
      signIn.mockImplementation(() => {
        order.push('signIn');
        return Promise.resolve();
      });
      navigate.mockImplementation(() => {
        order.push('navigate');
        return Promise.resolve(true);
      });
      api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

      store.setCode('482719');
      await settle();

      expect(order).toEqual(['signIn', 'navigate']);
    });

    it('does not confirm twice while the first request runs', async () => {
      const pending = deferred<typeof LOGIN_KNOWN>();
      api.verifyCode.mockReturnValue(pending.promise);

      store.setCode('482719');
      await store.confirm();
      pending.resolve(LOGIN_KNOWN);
      await settle();

      expect(api.verifyCode).toHaveBeenCalledTimes(1);
    });

    it('does nothing when "Confirmar" is pressed with fewer than six digits', async () => {
      store.setCode('4827');

      await store.confirm();

      expect(api.verifyCode).not.toHaveBeenCalled();
    });

    it('confirms again when "Confirmar" is pressed with six digits that were not refused', async () => {
      // Seis dígitos no campo e nenhum erro de código registrado (a tentativa anterior só falhou na conexão).
      api.verifyCode.mockRejectedValueOnce(networkFailure());
      store.setCode('482719');
      await settle();
      api.verifyCode.mockClear();
      api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

      await store.confirm();

      expect(api.verifyCode).toHaveBeenCalledTimes(1);
    });

    describe('a wrong code', () => {
      beforeEach(async () => {
        api.verifyCode.mockRejectedValue(
          apiFailure(400, 'identity.code.rejected', { attemptsLeft: 2 }),
        );
        store.setCode('482719');
        await settle();
      });

      it('shows the attempts left and marks the field as wrong, keeping the digits', () => {
        expect(store.codeProblem()).toEqual({ kind: 'rejected', attemptsLeft: 2 });
        expect(store.codeStatus()).toBe('error');
        expect(store.code()).toBe('482719');
        expect(store.step()).toBe('code');
        expect(signIn).not.toHaveBeenCalled();
      });

      it('clears the error as soon as the code is edited', () => {
        store.setCode('48271');

        expect(store.codeProblem()).toBeNull();
        expect(store.codeStatus()).toBe('idle');
      });

      it('does not spend another attempt on the same wrong code: it clears the digits and asks for the focus', async () => {
        const before = store.focusTick();
        api.verifyCode.mockClear();

        await store.confirm();

        expect(api.verifyCode).not.toHaveBeenCalled();
        expect(store.code()).toBe('');
        expect(store.focusTick()).toBeGreaterThan(before);
        expect(store.codeProblem()).toEqual({ kind: 'rejected', attemptsLeft: 2 });
      });

      it('confirms a different code normally', async () => {
        api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

        store.setCode('999999');
        await settle();

        expect(api.verifyCode).toHaveBeenLastCalledWith(DIGITS, '999999');
        expect(navigate).toHaveBeenCalledWith('/');
      });
    });

    it('reads a missing attemptsLeft as none', async () => {
      api.verifyCode.mockRejectedValue(apiFailure(400, 'identity.code.rejected'));

      store.setCode('482719');
      await settle();

      expect(store.codeProblem()).toEqual({ kind: 'rejected', attemptsLeft: 0 });
    });

    describe('an expired code', () => {
      beforeEach(async () => {
        api.verifyCode.mockRejectedValue(apiFailure(400, 'identity.code.expired'));
        store.setCode('111111');
        await settle();
      });

      it('empties the field, turns it off and lets the person ask for a new code', () => {
        expect(store.codeProblem()).toEqual({ kind: 'expired' });
        expect(store.codeStatus()).toBe('expired');
        expect(store.expired()).toBe(true);
        expect(store.code()).toBe('');
        expect(store.confirmReady()).toBe(true);
        expect(store.waitingToResend()).toBe(false);
      });

      it('keeps the expired state while the (turned off) field sends stray input', () => {
        store.setCode('1');

        expect(store.codeProblem()).toEqual({ kind: 'expired' });
      });

      it('asks for a new code when the button is pressed, and then shows the notice', async () => {
        api.requestCode.mockResolvedValueOnce({
          maskedPhone: '(47) 9****-7766',
          resendAfterSeconds: 60,
          requestsLeft: 1,
        });

        await store.confirm();

        expect(api.requestCode).toHaveBeenCalledTimes(2);
        expect(store.codeProblem()).toBeNull();
        expect(store.resent()).toBe(true);
        expect(store.requestsLeft()).toBe(1);
        expect(store.resend.remaining()).toBe(60);
        expect(api.verifyCode).toHaveBeenCalledTimes(1);
      });
    });

    it.each([
      ['locked', 'identity.login.locked', 892, 'attempts'],
      ['rate limited', 'http.rate_limited', 90, 'address'],
    ])('shows the block screen when the answer is %s', async (_name, code, wait, reason) => {
      api.verifyCode.mockRejectedValue(apiFailure(429, code, { retryAfterSeconds: wait }));

      store.setCode('000000');
      await settle();

      expect(store.step()).toBe('blocked');
      expect(store.block()).toBe(reason);
      expect(store.code()).toBe('');
      expect(store.resend.remaining()).toBe(0);
      expect(store.blockWait.remaining()).toBe(wait);
    });

    it.each([
      ['a server error', apiFailure(500, 'internal.error')],
      ['no network', networkFailure()],
    ])(
      'says it could not confirm on %s, and does not count it as a wrong code',
      async (_name, failure) => {
        api.verifyCode.mockRejectedValue(failure);

        store.setCode('482719');
        await settle();

        expect(store.codeProblem()).toEqual({ kind: 'verify-failed' });
        expect(store.codeStatus()).toBe('idle');
        expect(store.step()).toBe('code');
        expect(store.busy()).toBe(false);
      },
    );

    it('lets the person try the same code again after a connection failure', async () => {
      api.verifyCode.mockRejectedValueOnce(networkFailure());
      store.setCode('482719');
      await settle();
      api.verifyCode.mockResolvedValue(LOGIN_KNOWN);

      await store.confirm();

      expect(api.verifyCode).toHaveBeenCalledTimes(2);
      expect(navigate).toHaveBeenCalledWith('/');
    });
  });

  it('does not confirm a code on the phone step', async () => {
    store.setCode('482719');
    await settle();

    expect(api.verifyCode).not.toHaveBeenCalled();
  });

  describe('the wait for a new code', () => {
    beforeEach(async () => {
      await toCodeStep({ maskedPhone: '(47) 9****-7766', resendAfterSeconds: 3, requestsLeft: 2 });
    });

    it('counts down, and lets the person ask again when it ends', () => {
      expect(store.waitingToResend()).toBe(true);

      jest.advanceTimersByTime(3000);

      expect(store.resend.remaining()).toBe(0);
      expect(store.waitingToResend()).toBe(false);
    });

    it('sends a new code, with the notice and how many requests are left', async () => {
      jest.advanceTimersByTime(3000);
      api.requestCode.mockResolvedValueOnce({
        maskedPhone: '(47) 9****-7766',
        resendAfterSeconds: 60,
        requestsLeft: 1,
      });
      store.setCode('48');

      await store.resendCode();

      expect(store.resent()).toBe(true);
      expect(store.requestsLeft()).toBe(1);
      expect(store.resend.remaining()).toBe(60);
      expect(store.code()).toBe('');
      expect(store.step()).toBe('code');
    });

    it('takes the notice away again when the person goes back to the phone', async () => {
      jest.advanceTimersByTime(3000);
      api.requestCode.mockResolvedValueOnce(CODE_SENT);
      await store.resendCode();

      store.changeNumber();

      expect(store.resent()).toBe(false);
      expect(store.requestsLeft()).toBeNull();
    });

    it('says the SMS could not be sent when the resend fails, and stays on the code step', async () => {
      jest.advanceTimersByTime(3000);
      api.requestCode.mockRejectedValueOnce(networkFailure());

      await store.resendCode();

      expect(store.step()).toBe('code');
      expect(store.codeProblem()).toEqual({ kind: 'send-failed' });
      expect(store.phoneProblem()).toBeNull();
    });

    it.each([['identity.sms.limit_reached'], ['identity.sms.busy']])(
      'says the SMS is unavailable when the resend meets %s, and stays on the code step',
      async (code) => {
        jest.advanceTimersByTime(3000);
        api.requestCode.mockRejectedValueOnce(apiFailure(503, code, { retryAfterSeconds: 3000 }));

        await store.resendCode();

        expect(store.step()).toBe('code');
        expect(store.codeProblem()).toEqual({ kind: 'sms-unavailable' });
        expect(store.phoneProblem()).toBeNull();
      },
    );

    it('shows the block screen when the limit per hour was reached on the resend', async () => {
      jest.advanceTimersByTime(3000);
      api.requestCode.mockRejectedValueOnce(
        apiFailure(429, 'identity.code.too_many_requests', { retryAfterSeconds: 1800 }),
      );

      await store.resendCode();

      expect(store.step()).toBe('blocked');
      expect(store.blockWait.remaining()).toBe(1800);
    });
  });

  describe('changing the number', () => {
    it('goes back to the phone step with the number still filled in', async () => {
      await toCodeStep();
      store.setCode('48');

      store.changeNumber();

      expect(store.step()).toBe('phone');
      expect(store.phone()).toBe(PHONE);
      expect(store.code()).toBe('');
      expect(store.resend.remaining()).toBe(0);
      expect(store.codeProblem()).toBeNull();
    });

    it('stops the wait timer, so nothing keeps running behind the phone step', async () => {
      await toCodeStep();

      store.changeNumber();

      expect(jest.getTimerCount()).toBe(0);
    });
  });

  describe('the block screen', () => {
    beforeEach(async () => {
      api.requestCode.mockRejectedValue(
        apiFailure(429, 'identity.login.locked', { retryAfterSeconds: 2 }),
      );
      store.setPhone(PHONE);
      await store.submitPhone();
    });

    it('counts down the wait', () => {
      expect(store.blockWait.remaining()).toBe(2);

      jest.advanceTimersByTime(2000);

      expect(store.blockWait.remaining()).toBe(0);
    });

    it('goes back to the phone step, with the number, when the person restarts', () => {
      jest.advanceTimersByTime(2000);

      store.restart();

      expect(store.step()).toBe('phone');
      expect(store.block()).toBeNull();
      expect(store.phone()).toBe(PHONE);
      expect(jest.getTimerCount()).toBe(0);
    });
  });
});
