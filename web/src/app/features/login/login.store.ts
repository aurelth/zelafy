import { DestroyRef, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import {
  patchState,
  signalStore,
  withComputed,
  withMethods,
  withProps,
  withState,
} from '@ngrx/signals';
import { AuthApi } from '../../core/auth/auth.api';
import { LoginResult } from '../../core/auth/auth.models';
import { AuthStore } from '../../core/auth/auth.store';
import { LoginMode } from '../../core/auth/login-mode';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { RETURN_URL_PARAM, currentReturnUrl } from '../../core/auth/return-url';
import { CODE_LENGTH, CodeFieldStatus } from '../../shared/ui/code-field/code-field';
import { Countdown } from '../../shared/util/countdown';
import { PHONE_DIGITS, isMobilePhone, maskPhone, phoneDigits } from '../../shared/util/phone';

export type LoginStep = 'phone' | 'code' | 'blocked';

/** attempts: códigos errados ou pedidos demais para este celular; address: pedidos demais deste endereço de internet. */
export type BlockReason = 'attempts' | 'address';

export type PhoneProblem = 'invalid' | 'send-failed' | 'sms-unavailable' | 'enter-failed';

export type CodeProblem =
  | { readonly kind: 'rejected'; readonly attemptsLeft: number }
  | { readonly kind: 'expired' }
  | { readonly kind: 'send-failed' }
  | { readonly kind: 'sms-unavailable' }
  | { readonly kind: 'verify-failed' };

interface LoginState {
  step: LoginStep;
  /** Como a pessoa digitou, já com a máscara: (47) 98888-7766. */
  phone: string;
  /** O celular escondido no meio, para mostrar na tela do código. */
  maskedPhone: string;
  phoneProblem: PhoneProblem | null;
  code: string;
  codeProblem: CodeProblem | null;
  /** O último código que a API recusou: confirmar o mesmo de novo só gastaria uma tentativa. */
  lastRejected: string | null;
  /** Mostra o aviso amarelo "Enviamos um novo código", só depois de um reenvio. */
  resent: boolean;
  requestsLeft: number | null;
  block: BlockReason | null;
  busy: boolean;
  /** Sobe a cada pedido para a tela devolver o foco ao campo do código. */
  focusTick: number;
}

const INITIAL: LoginState = {
  step: 'phone',
  phone: '',
  maskedPhone: '',
  phoneProblem: null,
  code: '',
  codeProblem: null,
  lastRejected: null,
  resent: false,
  requestsLeft: null,
  block: null,
  busy: false,
  focusTick: 0,
};

/** O teto de SMS do sistema (hora ou dia) ou o envio ocupado: a API recusa com 503 e um destes dois códigos. */
const isSmsUnavailable = (code: string): boolean =>
  code === ProblemCodes.smsLimitReached || code === ProblemCodes.smsBusy;

/** O que dizer quando o pedido do código falha no passo do celular. */
const phoneProblemOf = (status: number, code: string): PhoneProblem => {
  if (isSmsUnavailable(code)) {
    return 'sms-unavailable';
  }
  return status === 400 ? 'invalid' : 'send-failed';
};

/** Se a API mandar o bloqueio sem dizer por quanto tempo (não deveria), este é o tempo mostrado. */
const FALLBACK_WAIT_SECONDS = 60;

/**
 * O estado do login por código: celular, código, bloqueio. Cada página de login cria o seu (providers da
 * página), então sair da tela esquece tudo, inclusive os temporizadores.
 */
export const LoginStore = signalStore(
  withState<LoginState>(INITIAL),
  withProps(() => {
    const destroyRef = inject(DestroyRef);
    return { resend: new Countdown(destroyRef), blockWait: new Countdown(destroyRef) };
  }),
  withComputed((store) => {
    const expired = computed(() => store.codeProblem()?.kind === 'expired');
    const { codeRequired } = inject(LoginMode);
    return {
      /** Neste ambiente o celular basta (só no desenvolvimento): o botão é "Entrar" e não sai SMS. */
      directly: computed(() => !codeRequired()),
      phoneReady: computed(() => isMobilePhone(store.phone())),
      digits: computed(() => phoneDigits(store.phone())),
      expired,
      confirmReady: computed(() => store.code().length === CODE_LENGTH || expired()),
      waitingToResend: computed(
        () => store.step() === 'code' && !expired() && store.resend.remaining() > 0,
      ),
      codeStatus: computed<CodeFieldStatus>(() => {
        const kind = store.codeProblem()?.kind;
        return kind === 'rejected' ? 'error' : kind === 'expired' ? 'expired' : 'idle';
      }),
    };
  }),
  withMethods((store, api = inject(AuthApi), auth = inject(AuthStore), router = inject(Router)) => {
    const showBlocked = (reason: BlockReason, seconds: number | null): void => {
      store.resend.stop();
      patchState(store, {
        step: 'blocked',
        block: reason,
        code: '',
        codeProblem: null,
        lastRejected: null,
        resent: false,
        requestsLeft: null,
      });
      store.blockWait.start(seconds ?? FALLBACK_WAIT_SECONDS);
    };

    /** A tela do código, com o campo vazio e o foco de volta nele. */
    const showCodeStep = (
      maskedPhone: string,
      sent: { resent: boolean; requestsLeft: number | null },
    ): void => {
      patchState(store, {
        step: 'code',
        maskedPhone,
        code: '',
        codeProblem: null,
        lastRejected: null,
        resent: sent.resent,
        requestsLeft: sent.requestsLeft,
        focusTick: store.focusTick() + 1,
      });
    };

    /** O celular ou o endereço está em pausa: a tela de bloqueio com a contagem. */
    const handleBlock = (code: string, retryAfterSeconds: number | null): boolean => {
      if (code === ProblemCodes.rateLimited) {
        showBlocked('address', retryAfterSeconds);
        return true;
      }
      if (code === ProblemCodes.tooManyRequests || code === ProblemCodes.loginLocked) {
        showBlocked('attempts', retryAfterSeconds);
        return true;
      }
      return false;
    };

    const requestCode = async (isResend: boolean): Promise<void> => {
      if (store.busy()) {
        return;
      }
      patchState(store, { busy: true, phoneProblem: null });
      try {
        const sent = await api.requestCode(store.digits());
        showCodeStep(sent.maskedPhone, {
          resent: isResend,
          requestsLeft: isResend ? sent.requestsLeft : null,
        });
        store.resend.start(sent.resendAfterSeconds);
      } catch (error: unknown) {
        const problem = toProblem(error);
        if (handleBlock(problem.code, problem.retryAfterSeconds)) {
          return;
        }
        if (problem.code === ProblemCodes.waitToResend) {
          // Já existe um código a caminho (o celular acabou de pedir um): a tela do código, com a espera que falta.
          showCodeStep(maskPhone(store.digits()), { resent: false, requestsLeft: null });
          store.resend.start(problem.retryAfterSeconds ?? FALLBACK_WAIT_SECONDS);
        } else if (store.step() === 'code') {
          patchState(store, {
            codeProblem: {
              kind: isSmsUnavailable(problem.code) ? 'sms-unavailable' : 'send-failed',
            },
          });
        } else {
          patchState(store, { phoneProblem: phoneProblemOf(problem.status, problem.code) });
        }
      } finally {
        patchState(store, { busy: false });
      }
    };

    /** A sessão abriu: guarda quem entrou e sai da tela. */
    const finish = async (login: LoginResult): Promise<void> => {
      await auth.signIn(login);
      // Quem veio de uma página que pede conta (o painel, "Atender pelo Zelafy") volta a ela; o cadastro vem antes
      // de tudo, e o destino segue na URL dele para a pessoa chegar lá quando o terminar.
      const returnTo = currentReturnUrl(router);
      const signup = returnTo
        ? `/cadastro?${RETURN_URL_PARAM}=${encodeURIComponent(returnTo)}`
        : '/cadastro';
      await router.navigateByUrl(login.profileComplete ? (returnTo ?? '/') : signup);
    };

    /** Entra só com o celular. A conta de Admin o servidor recusa: aí segue o caminho do código, como sempre. */
    const enterDirectly = async (): Promise<void> => {
      if (store.busy()) {
        return;
      }
      patchState(store, { busy: true, phoneProblem: null });
      let needsCode = false;
      try {
        await finish(await api.enterDirectly(store.digits()));
      } catch (error: unknown) {
        const problem = toProblem(error);
        needsCode = problem.code === ProblemCodes.loginCodeRequired;
        if (!needsCode && !handleBlock(problem.code, problem.retryAfterSeconds)) {
          patchState(store, { phoneProblem: problem.status === 400 ? 'invalid' : 'enter-failed' });
        }
      } finally {
        patchState(store, { busy: false });
      }
      if (needsCode) {
        await requestCode(false);
      }
    };

    const verify = async (): Promise<void> => {
      if (store.busy() || store.step() !== 'code' || store.code().length !== CODE_LENGTH) {
        return;
      }
      const code = store.code();
      patchState(store, { busy: true });
      try {
        await finish(await api.verifyCode(store.digits(), code));
      } catch (error: unknown) {
        const problem = toProblem(error);
        if (handleBlock(problem.code, problem.retryAfterSeconds)) {
          return;
        }
        if (problem.code === ProblemCodes.codeRejected) {
          patchState(store, {
            codeProblem: { kind: 'rejected', attemptsLeft: problem.attemptsLeft ?? 0 },
            lastRejected: code,
          });
        } else if (problem.code === ProblemCodes.codeExpired) {
          patchState(store, { codeProblem: { kind: 'expired' }, code: '' });
        } else {
          patchState(store, { codeProblem: { kind: 'verify-failed' } });
        }
      } finally {
        patchState(store, { busy: false });
      }
    };

    return {
      setPhone(phone: string): void {
        // Com o botão "Entrar" desabilitado, o número completo sem o 9 precisa dizer por quê: ninguém consegue tocar nele.
        const stuck =
          store.directly() && phoneDigits(phone).length === PHONE_DIGITS && !isMobilePhone(phone);
        patchState(store, { phone, phoneProblem: stuck ? 'invalid' : null });
      },

      submitPhone(): Promise<void> {
        if (!store.phoneReady()) {
          patchState(store, { phoneProblem: 'invalid' });
          return Promise.resolve();
        }
        return store.directly() ? enterDirectly() : requestCode(false);
      },

      /** Digitou (ou colou) um código: o erro anterior some, e com os 6 dígitos a confirmação sai sozinha. */
      setCode(code: string): void {
        patchState(store, {
          code,
          codeProblem: store.codeProblem()?.kind === 'expired' ? store.codeProblem() : null,
        });
        if (code.length === CODE_LENGTH) {
          void verify();
        }
      },

      /** O botão "Confirmar" (ou "Enviar novo código", quando o código expirou). */
      confirm(): Promise<void> {
        if (store.expired()) {
          return requestCode(true);
        }
        if (store.code().length !== CODE_LENGTH) {
          return Promise.resolve();
        }
        if (store.code() === store.lastRejected()) {
          // O mesmo código recusado: não gasta outra tentativa. Limpa os dígitos e devolve o foco.
          patchState(store, { code: '', focusTick: store.focusTick() + 1 });
          return Promise.resolve();
        }
        return verify();
      },

      resendCode(): Promise<void> {
        return requestCode(true);
      },

      /** Volta para o celular, que continua preenchido. */
      changeNumber(): void {
        store.resend.stop();
        patchState(store, {
          step: 'phone',
          code: '',
          codeProblem: null,
          lastRejected: null,
          resent: false,
          requestsLeft: null,
          phoneProblem: null,
        });
      },

      /** Da tela de bloqueio, depois da espera. */
      restart(): void {
        store.blockWait.stop();
        patchState(store, { step: 'phone', block: null, phoneProblem: null });
      },
    };
  }),
);
