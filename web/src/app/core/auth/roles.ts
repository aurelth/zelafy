import { RoleCode } from './auth.models';

/** Como cada papel aparece para a pessoa (os códigos são os da API). */
export const ROLE_LABELS: Readonly<Record<RoleCode, string>> = {
  client: 'Cliente',
  professional: 'Profissional',
  admin: 'Administração',
};

/** Os papéis de quem entrou, na ordem em que a API os mandou, já com o texto de tela. */
export const roleLabels = (roles: readonly RoleCode[] | undefined): string[] =>
  (roles ?? []).map((role) => ROLE_LABELS[role]);

export const isProfessional = (roles: readonly RoleCode[] | undefined): boolean =>
  (roles ?? []).includes('professional');

/**
 * Quem administra. Serve só para o que a tela mostra (o cartão do Perfil): quem de fato pode entrar no painel é
 * decidido pelo servidor, que confere o papel no token em cada chamada.
 */
export const isAdmin = (roles: readonly RoleCode[] | undefined): boolean =>
  (roles ?? []).includes('admin');
