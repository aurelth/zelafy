import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { DocumentType } from '../../atender/professional-profile.models';
import { QueueStatus, VerificationCase, VerificationQueue } from './verification.models';

const ROUTE = '/api/admin/verifications';

/**
 * As rotas do Admin para conferir cadastros. Só falam HTTP: a tela decide o que fazer com cada resposta. O token
 * da sessão vai pelo interceptor, como em toda chamada `/api/`. Quem não é Admin recebe 403 em todas elas.
 */
@Injectable({ providedIn: 'root' })
export class AdminVerificationApi {
  private readonly http = inject(HttpClient);

  /** A fila de um estado (do mais antigo ao mais novo na análise; os decididos, o mais recente primeiro). */
  list(status: QueueStatus): Promise<VerificationQueue> {
    return firstValueFrom(this.http.get<VerificationQueue>(ROUTE, { params: { status } }));
  }

  get(userId: string): Promise<VerificationCase> {
    return firstValueFrom(this.http.get<VerificationCase>(`${ROUTE}/${userId}`));
  }

  /**
   * A foto de um documento. A rota pede o token, então a imagem não cabe num `<img src>`: vem como bytes e a tela
   * a mostra por um endereço local (`URL.createObjectURL`).
   */
  document(userId: string, type: DocumentType): Promise<Blob> {
    return firstValueFrom(
      this.http.get(`${ROUTE}/${userId}/documents/${type}`, { responseType: 'blob' }),
    );
  }

  /** Aprova o cadastro: o perfil passa a aparecer na busca e a pessoa recebe o aviso por SMS. 204. */
  async approve(userId: string): Promise<void> {
    await firstValueFrom(this.http.post(`${ROUTE}/${userId}/approval`, null));
  }

  /** Pede o ajuste, com o motivo que a pessoa vai ler (até 300 letras). 204. */
  async requestAdjustment(userId: string, note: string): Promise<void> {
    await firstValueFrom(this.http.post(`${ROUTE}/${userId}/adjustment`, { note }));
  }
}
