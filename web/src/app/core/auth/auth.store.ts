import { inject } from '@angular/core';
import { Router } from '@angular/router';
import {
  patchState,
  signalStore,
  withHooks,
  withMethods,
  withProps,
  withState,
} from '@ngrx/signals';
import { SafeStorage } from '../storage/safe-storage';
import { AuthApi } from './auth.api';
import { CurrentUser, LoginResult, ProfileCompleted } from './auth.models';
import { toProblem } from '../http/problem';

/**
 * Lembrete sem dado pessoal de que este navegador já entrou. Serve só para não pedir a renovação
 * da sessão a quem nunca entrou (o cookie é HttpOnly: o JavaScript não sabe se ele existe).
 */
export const SESSION_HINT_KEY = 'zelafy-session';

export type AuthStatus = 'unknown' | 'anonymous' | 'authenticated';

/** renewed: token novo; invalid: a sessão acabou; unavailable: não deu para saber (sem rede, servidor fora). */
export type RenewOutcome = 'renewed' | 'invalid' | 'unavailable';

interface AuthState {
  status: AuthStatus;
  /** O token de acesso vive só aqui, em memória: nunca em localStorage nem em cookie legível. */
  accessToken: string | null;
  profileComplete: boolean;
  user: CurrentUser | null;
}

const SIGNED_OUT: AuthState = {
  status: 'anonymous',
  accessToken: null,
  profileComplete: false,
  user: null,
};

export const AuthStore = signalStore(
  { providedIn: 'root' },
  withState<AuthState>({ ...SIGNED_OUT, status: 'unknown' }),
  withProps(() => {
    let markReady: () => void = () => undefined;
    const ready = new Promise<void>((resolve) => {
      markReady = resolve;
    });
    return { ready, _markReady: markReady };
  }),
  withMethods(
    (store, api = inject(AuthApi), storage = inject(SafeStorage), router = inject(Router)) => {
      let inflight: Promise<RenewOutcome> | null = null;

      const clearSession = (): void => {
        storage.remove(SESSION_HINT_KEY);
        patchState(store, SIGNED_OUT);
      };

      /** Quem chamar junto recebe a mesma renovação: o refresh token só pode ser usado uma vez. */
      const renewSession = (): Promise<RenewOutcome> => {
        inflight ??= api
          .refresh()
          .then(
            (renewed): RenewOutcome => {
              patchState(store, { status: 'authenticated', accessToken: renewed.accessToken });
              return 'renewed';
            },
            (error: unknown): RenewOutcome =>
              toProblem(error).status === 401 ? 'invalid' : 'unavailable',
          )
          .finally(() => {
            inflight = null;
          });
        return inflight;
      };

      /** Busca quem é a pessoa. Devolve falso se não deu (a sessão segue valendo). */
      const loadUser = async (): Promise<boolean> => {
        try {
          const user = await api.me();
          patchState(store, { user, profileComplete: user.profileComplete });
          return true;
        } catch {
          return false;
        }
      };

      const restore = async (): Promise<void> => {
        try {
          if (storage.get(SESSION_HINT_KEY) === null) {
            patchState(store, SIGNED_OUT);
            return;
          }
          const outcome = await renewSession();
          if (outcome === 'renewed' && (await loadUser())) {
            return;
          }
          if (outcome === 'invalid') {
            storage.remove(SESSION_HINT_KEY);
          }
          // Sem saber quem é (ou sem rede), a pessoa vê a tela de entrar; o lembrete fica para a próxima vez.
          patchState(store, SIGNED_OUT);
        } finally {
          store._markReady();
        }
      };

      return {
        restore,
        renewSession,

        /** Abre a sessão depois do código confirmado. O nome vem de uma segunda chamada, que pode falhar sem derrubar a entrada. */
        async signIn(login: LoginResult): Promise<void> {
          storage.set(SESSION_HINT_KEY, '1');
          patchState(store, {
            status: 'authenticated',
            accessToken: login.accessToken,
            profileComplete: login.profileComplete,
            user: null,
          });
          await loadUser();
        },

        /** O cadastro concluído troca o token (o novo leva o papel) e traz a pessoa pronta. */
        completeProfile(completed: ProfileCompleted): void {
          storage.set(SESSION_HINT_KEY, '1');
          patchState(store, {
            status: 'authenticated',
            accessToken: completed.accessToken,
            profileComplete: true,
            user: completed.user,
          });
        },

        /** Guarda a pessoa como a API acabou de devolvê-la (o nome mudou, por exemplo). A sessão não muda. */
        setUser(user: CurrentUser): void {
          patchState(store, { user, profileComplete: user.profileComplete });
        },

        /** Descobre de novo quem é a pessoa (o cadastro já estava concluído, por exemplo). */
        loadUser,

        /** A sessão acabou no servidor: some do navegador e a pessoa volta para a tela de entrar. */
        async expireSession(): Promise<void> {
          clearSession();
          await router.navigateByUrl('/entrar');
        },

        async signOut(): Promise<void> {
          try {
            await api.logout();
          } catch {
            // Sem rede o servidor não soube: a sessão local acaba do mesmo jeito.
          }
          clearSession();
          await router.navigateByUrl('/');
        },
      };
    },
  ),
  withHooks({
    onInit(store) {
      void store.restore();
    },
  }),
);
