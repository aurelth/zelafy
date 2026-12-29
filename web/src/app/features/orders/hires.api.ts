import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Checkout, Hire, HireInput } from './hire.models';

const routeOf = (order: string): string => `/api/marketplace/orders/${order}`;

/** Contratar, pagar e desfazer, do lado do cliente. */
@Injectable({ providedIn: 'root' })
export class HiresApi {
  private readonly http = inject(HttpClient);

  checkout(order: string, proposal: string): Promise<Checkout> {
    return firstValueFrom(
      this.http.get<Checkout>(`${routeOf(order)}/proposals/${proposal}/checkout`),
    );
  }

  /** Repetir com o mesmo `id` devolve como ficou, sem cobrar de novo. */
  pay(order: string, hire: HireInput): Promise<Hire> {
    return firstValueFrom(this.http.post<Hire>(`${routeOf(order)}/hires`, hire));
  }

  /** Desfaz a contratação: o valor volta inteiro e o pedido é encerrado. */
  async cancel(order: string): Promise<void> {
    await firstValueFrom(this.http.post(`${routeOf(order)}/hire/cancellation`, null));
  }

  /** Só com o pagamento de mentira: diz se o Pix caiu ou se o prazo acabou. */
  simulate(order: string, paid: boolean): Promise<Hire> {
    return firstValueFrom(this.http.post<Hire>(`${routeOf(order)}/hire/simulation`, { paid }));
  }
}
