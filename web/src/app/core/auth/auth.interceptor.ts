import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { from, switchMap, throwError, catchError } from 'rxjs';
import { AuthStore } from './auth.store';

/** Estas rotas abrem ou encerram a sessão: não levam o token e não tentam renová-lo. */
const OPEN_ROUTES = new Set([
  '/api/auth/mode',
  '/api/auth/direct',
  '/api/auth/code',
  '/api/auth/code/verify',
  '/api/auth/refresh',
  '/api/auth/logout',
]);

const pathOf = (url: string): string => url.split('?')[0];

const withBearer = (request: HttpRequest<unknown>, token: string): HttpRequest<unknown> =>
  request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });

/**
 * Põe o token de acesso nas chamadas à API. Se a API responder 401 a uma chamada que levava token, renova a
 * sessão uma vez e repete a chamada; se a sessão acabou, a pessoa volta para a tela de entrar.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/') || OPEN_ROUTES.has(pathOf(request.url))) {
    return next(request);
  }

  const auth = inject(AuthStore);
  const token = auth.accessToken();
  if (token === null) {
    return next(request);
  }

  return next(withBearer(request, token)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }
      return from(auth.renewSession()).pipe(
        switchMap((outcome) => {
          const renewed = auth.accessToken();
          if (outcome === 'renewed' && renewed !== null) {
            // Uma tentativa só: se a repetida também der 401, o erro segue para quem chamou.
            return next(withBearer(request, renewed));
          }
          if (outcome === 'invalid') {
            void auth.expireSession();
          }
          return throwError(() => error);
        }),
      );
    }),
  );
};
