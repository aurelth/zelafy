import { jest } from '@jest/globals';
import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { AuthApi } from '../app/core/auth/auth.api';
import { CodeSent, CurrentUser, LoginResult, ProfileCompleted } from '../app/core/auth/auth.models';

/** O AuthApi trocado por funções que o teste controla. */
export type ApiMock = { [K in keyof AuthApi]: jest.Mock<AuthApi[K]> };

export function createApiMock(): ApiMock {
  return {
    loginMode: jest.fn<AuthApi['loginMode']>(),
    enterDirectly: jest.fn<AuthApi['enterDirectly']>(),
    requestCode: jest.fn<AuthApi['requestCode']>(),
    verifyCode: jest.fn<AuthApi['verifyCode']>(),
    refresh: jest.fn<AuthApi['refresh']>(),
    logout: jest.fn<AuthApi['logout']>(),
    me: jest.fn<AuthApi['me']>(),
    completeProfile: jest.fn<AuthApi['completeProfile']>(),
    updateProfile: jest.fn<AuthApi['updateProfile']>(),
  };
}

export const CODE_SENT: CodeSent = {
  maskedPhone: '(47) 9****-7766',
  resendAfterSeconds: 60,
  requestsLeft: 2,
};

export const LOGIN_NEW: LoginResult = {
  userId: 'u1',
  isNewUser: true,
  profileComplete: false,
  accessToken: 'access-1',
  accessTokenExpiresAt: '2026-12-14T00:15:00Z',
};

export const LOGIN_KNOWN: LoginResult = { ...LOGIN_NEW, isNewUser: false, profileComplete: true };

export const USER: CurrentUser = {
  id: 'u1',
  maskedPhone: '(47) 9****-7766',
  name: 'Marina Souza',
  roles: ['client'],
  profileComplete: true,
  createdAt: '2026-12-13T12:00:00Z',
  photoId: null,
  photoRemovedByTeam: false,
};

export const PROFILE_COMPLETED: ProfileCompleted = {
  user: USER,
  accessToken: 'access-2',
  accessTokenExpiresAt: '2026-12-14T00:30:00Z',
};

/** Uma resposta de erro da API no formato ProblemDetails, com o código e os campos extras. */
export function apiFailure(
  status: number,
  code: string,
  extra: Record<string, unknown> = {},
): HttpErrorResponse {
  const wait = extra['retryAfterSeconds'];
  return new HttpErrorResponse({
    status,
    url: '/api/x',
    error: { status, code, ...extra },
    headers: new HttpHeaders(typeof wait === 'number' ? { 'Retry-After': String(wait) } : {}),
  });
}

/** Sem rede: o navegador nem recebeu resposta. */
export const networkFailure = (): HttpErrorResponse =>
  new HttpErrorResponse({ status: 0, url: '/api/x', error: new ProgressEvent('error') });

/** Uma promessa que o teste resolve ou recusa quando quiser (para ver o estado "em andamento"). */
export function deferred<T>(): {
  promise: Promise<T>;
  resolve: (value: T) => void;
  reject: (reason: unknown) => void;
} {
  let resolve!: (value: T) => void;
  let reject!: (reason: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}
