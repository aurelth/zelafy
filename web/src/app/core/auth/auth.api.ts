import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  CodeSent,
  CurrentUser,
  LoginModeAnswer,
  LoginResult,
  ProfileChanges,
  ProfileCompleted,
  ProfileInput,
  RenewedToken,
} from './auth.models';

/** As rotas /api/auth/*. Só fala HTTP: quem decide o que fazer com a resposta são os stores. */
@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);

  loginMode(): Promise<LoginModeAnswer> {
    return firstValueFrom(this.http.get<LoginModeAnswer>('/api/auth/mode'));
  }

  /** Entra só com o celular. A rota só existe no desenvolvimento, e o Admin recebe de volta que precisa do código. */
  enterDirectly(phone: string): Promise<LoginResult> {
    return firstValueFrom(this.http.post<LoginResult>('/api/auth/direct', { phone }));
  }

  requestCode(phone: string): Promise<CodeSent> {
    return firstValueFrom(this.http.post<CodeSent>('/api/auth/code', { phone }));
  }

  verifyCode(phone: string, code: string): Promise<LoginResult> {
    return firstValueFrom(this.http.post<LoginResult>('/api/auth/code/verify', { phone, code }));
  }

  /** O refresh token viaja no cookie HttpOnly: aqui não há corpo nem token para passar. */
  refresh(): Promise<RenewedToken> {
    return firstValueFrom(this.http.post<RenewedToken>('/api/auth/refresh', null));
  }

  logout(): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/auth/logout', null));
  }

  me(): Promise<CurrentUser> {
    return firstValueFrom(this.http.get<CurrentUser>('/api/auth/me'));
  }

  completeProfile(input: ProfileInput): Promise<ProfileCompleted> {
    return firstValueFrom(this.http.post<ProfileCompleted>('/api/auth/profile', input));
  }

  /** Troca o nome de quem já concluiu o cadastro. A resposta é a pessoa como ela passa a ser vista. */
  updateProfile(changes: ProfileChanges): Promise<CurrentUser> {
    return firstValueFrom(this.http.patch<CurrentUser>('/api/auth/me', changes));
  }
}
