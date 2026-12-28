import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Offer, OfferProfile } from './offer.models';

const routeOf = (order: string): string => `/api/marketplace/orders/${order}/proposals`;

/** As propostas de um pedido da própria pessoa. */
@Injectable({ providedIn: 'root' })
export class OffersApi {
  private readonly http = inject(HttpClient);

  list(order: string): Promise<readonly Offer[]> {
    return firstValueFrom(this.http.get<readonly Offer[]>(routeOf(order)));
  }

  get(order: string, id: string): Promise<OfferProfile> {
    return firstValueFrom(this.http.get<OfferProfile>(`${routeOf(order)}/${id}`));
  }

  /** A foto de perfil de quem propôs: a rota pede o token, então vem como bytes. */
  photo(order: string, id: string): Promise<Blob> {
    return firstValueFrom(this.http.get(`${routeOf(order)}/${id}/photo`, { responseType: 'blob' }));
  }
}
