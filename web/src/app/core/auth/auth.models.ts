/**
 * Os papéis como a API os escreve (UserRoles.Code). Quem não concluiu o cadastro não tem nenhum. Só "client" e
 * "professional" se escolhem no cadastro; "admin" é dado por quem administra e a tela nunca o oferece.
 */
export type RoleCode = 'client' | 'professional' | 'admin';

/** GET /api/auth/mode: como se entra neste ambiente. Falso só no desenvolvimento, onde o celular basta. */
export interface LoginModeAnswer {
  readonly codeRequired: boolean;
}

/** POST /api/auth/code: o código foi enviado. */
export interface CodeSent {
  readonly maskedPhone: string;
  readonly resendAfterSeconds: number;
  /** Quantos pedidos ainda cabem na hora (o que a tela diz depois de um reenvio). */
  readonly requestsLeft: number;
}

/** POST /api/auth/code/verify e /api/auth/direct: a sessão abriu (o refresh token vai só no cookie). */
export interface LoginResult {
  readonly userId: string;
  readonly isNewUser: boolean;
  /** Falso leva a "Complete seu cadastro", inclusive para quem já entrou antes e não terminou. */
  readonly profileComplete: boolean;
  readonly accessToken: string;
  readonly accessTokenExpiresAt: string;
}

/** POST /api/auth/refresh. */
export interface RenewedToken {
  readonly accessToken: string;
  readonly accessTokenExpiresAt: string;
}

/** GET /api/auth/me. O celular vem mascarado: nem para o dono a tela precisa do número inteiro. */
export interface CurrentUser {
  readonly id: string;
  readonly maskedPhone: string;
  readonly name: string | null;
  readonly roles: readonly RoleCode[];
  readonly profileComplete: boolean;
  readonly createdAt: string;
  /** Qual é a foto de perfil (muda a cada troca), ou nulo sem foto: aí valem as iniciais. */
  readonly photoId: string | null;
  /** A equipe tirou a última foto; volta a falso quando a pessoa envia outra. */
  readonly photoRemovedByTeam: boolean;
}

/** POST /api/auth/profile: o cadastro concluído, já com um token de acesso que leva o papel. */
export interface ProfileCompleted {
  readonly user: CurrentUser;
  readonly accessToken: string;
  readonly accessTokenExpiresAt: string;
}

/**
 * O corpo de POST /api/auth/profile. `acceptedTerms` só pode ser `true`: o servidor recusa o cadastro sem o aceite dos
 * Termos de Uso e da Política de Privacidade (`identity.terms.not_accepted`) e grava a versão em vigor com a data.
 */
export interface ProfileInput {
  readonly name: string;
  readonly role: RoleCode;
  readonly acceptedTerms: true;
}

/** PATCH /api/auth/me: o que a pessoa pode trocar no próprio perfil (por ora, só o nome). */
export interface ProfileChanges {
  readonly name: string;
}
