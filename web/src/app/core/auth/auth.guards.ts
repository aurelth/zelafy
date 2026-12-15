import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthStore } from './auth.store';

/**
 * Pega o que a guarda precisa e espera a primeira leitura da sessão (a renovação silenciosa) antes de
 * decidir. O `inject` tem que vir antes do `await`: depois dele o contexto de injeção já se perdeu.
 */
const settled = async (): Promise<{ auth: InstanceType<typeof AuthStore>; router: Router }> => {
  const auth = inject(AuthStore);
  const router = inject(Router);
  await auth.ready;
  return { auth, router };
};

/** A tela de entrar é para quem ainda não entrou: quem já entrou segue para o que falta ou para o início. */
export const guestOnly: CanActivateFn = async () => {
  const { auth, router } = await settled();
  if (auth.status() !== 'authenticated') {
    return true;
  }
  return router.createUrlTree([auth.profileComplete() ? '/' : '/cadastro']);
};

/** "Complete seu cadastro" é só para quem entrou e ainda não completou. */
export const signupOnly: CanActivateFn = async () => {
  const { auth, router } = await settled();
  if (auth.status() !== 'authenticated') {
    return router.createUrlTree(['/entrar']);
  }
  return auth.profileComplete() ? router.createUrlTree(['/']) : true;
};

/** O início é aberto a todos, mas quem entrou e não completou o cadastro precisa terminar antes. */
export const homeAccess: CanActivateFn = async () => {
  const { auth, router } = await settled();
  if (auth.status() === 'authenticated' && !auth.profileComplete()) {
    return router.createUrlTree(['/cadastro']);
  }
  return true;
};

/**
 * As páginas de quem tem conta (o perfil, por exemplo): quem não entrou vai para a tela de entrar e quem
 * entrou e não completou o cadastro vai terminá-lo antes.
 */
export const memberOnly: CanActivateFn = async () => {
  const { auth, router } = await settled();
  if (auth.status() !== 'authenticated') {
    return router.createUrlTree(['/entrar']);
  }
  return auth.profileComplete() ? true : router.createUrlTree(['/cadastro']);
};
