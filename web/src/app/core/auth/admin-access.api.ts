import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/**
 * A pergunta ao servidor "esta pessoa pode entrar no painel?" (GET /api/admin/access). Responde sem corpo quando
 * pode; 403 quando não tem o papel de Admin no token; 401 quando a sessão não vale. A decisão é do servidor: a
 * tela só pergunta antes de abrir.
 */
@Injectable({ providedIn: 'root' })
export class AdminAccessApi {
  private readonly http = inject(HttpClient);

  check(): Promise<unknown> {
    return firstValueFrom(this.http.get('/api/admin/access', { observe: 'response' }));
  }
}
