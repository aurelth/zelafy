import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  OpenOrder,
  OpenOrderDetail,
  Proposal,
  ProposalInput,
  SentProposal,
} from './open-order.models';

const ROUTE = '/api/marketplace/professional';

/** O lado do profissional verificado: os pedidos que ele pode orçar e as propostas dele. */
@Injectable({ providedIn: 'root' })
export class OpenOrdersApi {
  private readonly http = inject(HttpClient);

  list(): Promise<readonly OpenOrder[]> {
    return firstValueFrom(this.http.get<readonly OpenOrder[]>(`${ROUTE}/orders`));
  }

  get(order: string): Promise<OpenOrderDetail> {
    return firstValueFrom(this.http.get<OpenOrderDetail>(`${ROUTE}/orders/${order}`));
  }

  /** A rota pede o token, então a foto vem como bytes. */
  photo(order: string, position: number): Promise<Blob> {
    return firstValueFrom(
      this.http.get(`${ROUTE}/orders/${order}/photos/${position}`, { responseType: 'blob' }),
    );
  }

  sent(): Promise<readonly SentProposal[]> {
    return firstValueFrom(this.http.get<readonly SentProposal[]>(`${ROUTE}/proposals`));
  }

  submit(order: string, proposal: ProposalInput): Promise<Proposal> {
    return firstValueFrom(this.http.post<Proposal>(`${ROUTE}/orders/${order}/proposals`, proposal));
  }

  /** Repetir não muda nada: a proposta continua retirada. */
  async withdraw(proposal: string): Promise<void> {
    await firstValueFrom(this.http.post(`${ROUTE}/proposals/${proposal}/withdrawal`, null));
  }
}
