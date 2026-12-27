import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Address, WaitingListPlace } from './address.models';

const ROUTE = '/api/marketplace';

/** "Onde vai ser?": o endereço de um CEP (aberto a todos) e a lista de espera das cidades (só para quem entrou). */
@Injectable({ providedIn: 'root' })
export class AddressApi {
  private readonly http = inject(HttpClient);

  /** O CEP vai no corpo, e não no endereço, para não ficar no log de pedidos. */
  find(postalCode: string): Promise<Address> {
    return firstValueFrom(this.http.post<Address>(`${ROUTE}/postal-code`, { postalCode }));
  }

  waitingList(ibgeCode: number): Promise<WaitingListPlace> {
    return firstValueFrom(this.http.get<WaitingListPlace>(`${ROUTE}/waiting-list/${ibgeCode}`));
  }

  /** Repetir não muda nada: a pessoa continua na lista. */
  joinWaitingList(ibgeCode: number): Promise<WaitingListPlace> {
    return firstValueFrom(
      this.http.put<WaitingListPlace>(`${ROUTE}/waiting-list/${ibgeCode}`, null),
    );
  }
}
