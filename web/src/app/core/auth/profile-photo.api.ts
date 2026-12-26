import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CurrentUser } from './auth.models';

const ROUTE = '/api/profile/photo';

/** A foto de perfil de quem entrou (`/api/profile/photo`). Só fala HTTP; o token vai pelo interceptor. */
@Injectable({ providedIn: 'root' })
export class ProfilePhotoApi {
  private readonly http = inject(HttpClient);

  /** A rota pede o token, então a foto não cabe num `<img src>`: vem como bytes. */
  get(): Promise<Blob> {
    return firstValueFrom(this.http.get(ROUTE, { responseType: 'blob' }));
  }

  /** Põe (ou troca) a foto, já recortada. A resposta é a pessoa como ela passa a ser vista. */
  set(photo: Blob): Promise<CurrentUser> {
    const form = new FormData();
    form.append('file', photo, 'foto.jpg');
    return firstValueFrom(this.http.put<CurrentUser>(ROUTE, form));
  }

  remove(): Promise<CurrentUser> {
    return firstValueFrom(this.http.delete<CurrentUser>(ROUTE));
  }
}
