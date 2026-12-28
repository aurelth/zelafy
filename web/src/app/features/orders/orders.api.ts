import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Order, OrderInput, OrderQuestions, OrderSummary } from './order.models';

const ROUTE = '/api/marketplace';

/** O pedido do cliente: as perguntas (abertas a todos), o envio e os pedidos de quem entrou. */
@Injectable({ providedIn: 'root' })
export class OrdersApi {
  private readonly http = inject(HttpClient);

  /** Sem serviço escolhido, vêm só as perguntas que todo serviço faz. */
  questions(service: string | null): Promise<OrderQuestions> {
    return firstValueFrom(
      this.http.get<OrderQuestions>(`${ROUTE}/questions`, { params: service ? { service } : {} }),
    );
  }

  /** O pedido em JSON e as fotos ao lado, na ordem. */
  submit(order: OrderInput, photos: readonly Blob[]): Promise<Order> {
    const form = new FormData();
    form.append('order', JSON.stringify(order));
    photos.forEach((photo, index) => {
      form.append('photos', photo, `foto-${index + 1}.jpg`);
    });
    return firstValueFrom(this.http.post<Order>(`${ROUTE}/orders`, form));
  }

  list(): Promise<readonly OrderSummary[]> {
    return firstValueFrom(this.http.get<readonly OrderSummary[]>(`${ROUTE}/orders`));
  }

  get(id: string): Promise<Order> {
    return firstValueFrom(this.http.get<Order>(`${ROUTE}/orders/${id}`));
  }

  /** Repetir não muda nada: o pedido continua cancelado. */
  cancel(id: string): Promise<Order> {
    return firstValueFrom(this.http.post<Order>(`${ROUTE}/orders/${id}/cancellation`, null));
  }

  /** A rota pede o token, então a foto não cabe num `<img src>`: vem como bytes. */
  photo(id: string, position: number): Promise<Blob> {
    return firstValueFrom(
      this.http.get(`${ROUTE}/orders/${id}/photos/${position}`, { responseType: 'blob' }),
    );
  }
}
