import { jest } from '@jest/globals';
import { Provider, signal } from '@angular/core';
import { AuthStatus, AuthStore } from '../app/core/auth/auth.store';
import { CurrentUser } from '../app/core/auth/auth.models';

/**
 * O AuthStore trocado por um falso com o que as telas leem (quem é, em que estado está) e as ações que elas
 * chamam (`signOut`, `loadUser`), para os testes de tela não montarem a sessão inteira.
 */
export interface AuthStoreFake {
  readonly provider: Provider;
  readonly signOut: jest.Mock<() => Promise<void>>;
  readonly loadUser: jest.Mock<() => Promise<boolean>>;
  readonly setUser: jest.Mock<(user: CurrentUser) => void>;
}

export function fakeAuthStore(status: AuthStatus, user: CurrentUser | null = null): AuthStoreFake {
  const signOut = jest.fn<() => Promise<void>>().mockResolvedValue(undefined);
  const loadUser = jest.fn<() => Promise<boolean>>().mockResolvedValue(true);
  const setUser = jest.fn<(user: CurrentUser) => void>();
  return {
    provider: {
      provide: AuthStore,
      useValue: {
        status: signal(status),
        user: signal(user),
        profileComplete: signal(user?.profileComplete ?? false),
        signOut,
        loadUser,
        setUser,
      },
    },
    signOut,
    loadUser,
    setUser,
  };
}

/** O texto da tela como a pessoa lê: espaços e quebras de linha juntos. */
export const textOf = (element: Element): string => element.textContent.replace(/\s+/g, ' ').trim();
