import { jest } from '@jest/globals';
import { Provider, WritableSignal, signal } from '@angular/core';
import { AuthStatus, AuthStore, RenewOutcome } from '../app/core/auth/auth.store';
import { CurrentUser } from '../app/core/auth/auth.models';

/**
 * O AuthStore trocado por um falso com o que as telas leem (quem é, em que estado está) e as ações que elas
 * chamam (`signOut`, `loadUser`), para os testes de tela não montarem a sessão inteira.
 */
export interface AuthStoreFake {
  readonly provider: Provider;
  /** Em que estado a sessão está: o teste pode trocá-lo (a pessoa entrou, saiu). */
  readonly status: WritableSignal<AuthStatus>;
  /** Quem entrou: o teste pode trocá-lo, como o AuthStore de verdade faz ao ler a pessoa de novo. */
  readonly user: WritableSignal<CurrentUser | null>;
  readonly signOut: jest.Mock<() => Promise<void>>;
  readonly loadUser: jest.Mock<() => Promise<boolean>>;
  readonly setUser: jest.Mock<(user: CurrentUser) => void>;
  readonly renewSession: jest.Mock<() => Promise<RenewOutcome>>;
  readonly expireSession: jest.Mock<() => Promise<void>>;
}

export function fakeAuthStore(status: AuthStatus, user: CurrentUser | null = null): AuthStoreFake {
  const signOut = jest.fn<() => Promise<void>>().mockResolvedValue(undefined);
  const loadUser = jest.fn<() => Promise<boolean>>().mockResolvedValue(true);
  const setUser = jest.fn<(user: CurrentUser) => void>();
  const renewSession = jest.fn<() => Promise<RenewOutcome>>().mockResolvedValue('renewed');
  const expireSession = jest.fn<() => Promise<void>>().mockResolvedValue(undefined);
  const current = signal(user);
  const now = signal(status);
  return {
    provider: {
      provide: AuthStore,
      useValue: {
        status: now,
        user: current,
        profileComplete: signal(user?.profileComplete ?? false),
        signOut,
        loadUser,
        setUser,
        renewSession,
        expireSession,
      },
    },
    status: now,
    user: current,
    signOut,
    loadUser,
    setUser,
    renewSession,
    expireSession,
  };
}

/** O texto da tela como a pessoa lê: espaços e quebras de linha juntos. */
export const textOf = (element: Element): string => element.textContent.replace(/\s+/g, ' ').trim();
