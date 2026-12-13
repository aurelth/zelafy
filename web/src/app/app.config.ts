import {
  ApplicationConfig,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideServiceWorker } from '@angular/service-worker';
import { routes } from './app.routes';
import { ThemeStore } from './core/theme/theme.store';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Cria o ThemeStore na partida: é ele que marca o tema no <html>.
    provideAppInitializer(() => {
      inject(ThemeStore);
    }),
    provideRouter(routes),
    // O service worker só vale no build de produção (ver "serviceWorker" no angular.json).
    // eslint-disable-next-line @typescript-eslint/no-unsafe-class-instance-assignment -- assinatura do Angular: pede a classe SwRegistrationOptions, mas aceita o objeto
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
  ],
};
