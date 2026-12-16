import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ProfessionalProfile, ProfessionalProfileInput } from './professional-profile.models';

const ROUTE = '/api/marketplace/professional-profile';

/**
 * A rota do perfil do profissional. Só fala HTTP: a tela decide o que fazer com a resposta. O GET responde 404
 * enquanto a pessoa nunca salvou o passo 1; o PUT grava o perfil e, na primeira vez, dá o papel de profissional.
 */
@Injectable({ providedIn: 'root' })
export class ProfessionalProfileApi {
  private readonly http = inject(HttpClient);

  get(): Promise<ProfessionalProfile> {
    return firstValueFrom(this.http.get<ProfessionalProfile>(ROUTE));
  }

  save(input: ProfessionalProfileInput): Promise<ProfessionalProfile> {
    return firstValueFrom(this.http.put<ProfessionalProfile>(ROUTE, input));
  }
}
