import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  DocumentType,
  ProfessionalProfile,
  ProfessionalProfileInput,
  Verification,
} from './professional-profile.models';

const ROUTE = '/api/marketplace/professional-profile';

/**
 * A rota do perfil do profissional. Só fala HTTP: a tela decide o que fazer com a resposta. O GET responde 404
 * enquanto a pessoa nunca salvou o passo 1; o PUT grava o perfil e, na primeira vez, dá o papel de profissional.
 * Os documentos do passo 2 têm rotas próprias (uma por tipo) e todas devolvem a verificação já atualizada.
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

  /** Envia (ou troca) uma foto: multipart com o arquivo no campo `file`. */
  uploadDocument(type: DocumentType, file: File): Promise<Verification> {
    const body = new FormData();
    body.append('file', file, file.name);
    return firstValueFrom(this.http.put<Verification>(`${ROUTE}/documents/${type}`, body));
  }

  removeDocument(type: DocumentType): Promise<Verification> {
    return firstValueFrom(this.http.delete<Verification>(`${ROUTE}/documents/${type}`));
  }

  /** Manda os quatro documentos para a análise da equipe; a API recusa se faltar algum ou se já estiver em análise. */
  submitVerification(): Promise<Verification> {
    return firstValueFrom(this.http.post<Verification>(`${ROUTE}/verification`, null));
  }
}
