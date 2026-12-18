import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { toProblem } from '../http/problem';
import { AdminAccessApi } from './admin-access.api';
import { AuthStore } from './auth.store';
import { RETURN_URL_PARAM, safeReturnUrl } from './return-url';
import { isAdmin } from './roles';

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

/**
 * A tela de entrar com o destino pedido, para a pessoa voltar a ele depois do código. Só um caminho interno e
 * simples (ver `safeReturnUrl`) vira "voltar"; com consulta ou âncora a pessoa entra e cai no início.
 */
const toSignIn = (router: Router, destination: string): UrlTree => {
  const returnTo = safeReturnUrl(destination);
  return router.createUrlTree(
    ['/entrar'],
    returnTo ? { queryParams: { [RETURN_URL_PARAM]: returnTo } } : {},
  );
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
 * As páginas de quem tem conta (o perfil, por exemplo): quem não entrou vai para a tela de entrar e volta à
 * página pedida depois do código; quem entrou e não completou o cadastro vai terminá-lo antes.
 */
export const memberOnly: CanActivateFn = async (_route, state) => {
  const { auth, router } = await settled();
  if (auth.status() !== 'authenticated') {
    return toSignIn(router, state.url);
  }
  return auth.profileComplete() ? true : router.createUrlTree(['/cadastro']);
};

/** O que o servidor respondeu à pergunta "pode entrar no painel?". */
type AdminAnswer = 'allowed' | 'denied' | 'signed-out' | 'unavailable';

const askAdminAccess = async (api: AdminAccessApi): Promise<AdminAnswer> => {
  try {
    await api.check();
    return 'allowed';
  } catch (error: unknown) {
    const { status } = toProblem(error);
    return status === 403 ? 'denied' : status === 401 ? 'signed-out' : 'unavailable';
  }
};

/**
 * O painel administrativo. Quem não entrou vai para a tela de entrar e volta ao painel depois do código; quem
 * não concluiu o cadastro vai terminá-lo. Para quem entrou, a decisão é do servidor: a guarda pergunta a ele
 * (`/api/admin/access`) e só abre com a resposta "pode". Sem o papel, sem resposta ou com erro, a pessoa vê
 * "Sem acesso" (na dúvida, fechado).
 *
 * Quem acabou de receber o papel ainda tem um token antigo, sem ele: se a tela já sabe que a pessoa é Admin
 * (a leitura de quem é vem do banco) e o servidor disse não, a sessão é renovada uma vez (o token novo traz o
 * papel) e a pergunta se repete. Quem não é Admin nunca dispara essa renovação.
 */
export const adminOnly: CanActivateFn = async () => {
  const adminAccess = inject(AdminAccessApi);
  const { auth, router } = await settled();
  const signIn = () => toSignIn(router, '/admin');

  if (auth.status() !== 'authenticated') {
    return signIn();
  }
  if (!auth.profileComplete()) {
    return router.createUrlTree(['/cadastro']);
  }

  let answer = await askAdminAccess(adminAccess);
  if (
    answer === 'denied' &&
    isAdmin(auth.user()?.roles) &&
    (await auth.renewSession()) === 'renewed'
  ) {
    answer = await askAdminAccess(adminAccess);
  }

  if (answer === 'allowed') {
    return true;
  }
  return answer === 'signed-out' ? signIn() : router.createUrlTree(['/admin/sem-acesso']);
};
