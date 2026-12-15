import {
  ApplicationConfig,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withInMemoryScrolling } from '@angular/router';
import { provideServiceWorker } from '@angular/service-worker';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { AuthStore } from './core/auth/auth.store';
import { ThemeStore } from './core/theme/theme.store';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Cria o ThemeStore e o AuthStore na partida: o primeiro marca o tema no <html>; o segundo
    // começa a renovação silenciosa da sessão sem atrasar a primeira tela.
    provideAppInitializer(() => {
      inject(ThemeStore);
      inject(AuthStore);
    }),
    // Âncoras (#profissionais, #garantia) e volta ao topo ao trocar de página, que o roteador não faz sozinho.
    provideRouter(
      routes,
      withInMemoryScrolling({ anchorScrolling: 'enabled', scrollPositionRestoration: 'enabled' }),
    ),
    provideHttpClient(withInterceptors([authInterceptor])),
    // O service worker só vale no build de produção (ver "serviceWorker" no angular.json).
    // eslint-disable-next-line @typescript-eslint/no-unsafe-class-instance-assignment -- assinatura do Angular: pede a classe SwRegistrationOptions, mas aceita o objeto
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
  ],
};
