import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PublicCatalog } from './catalog.models';

/** A rota pública do catálogo. */
export const CATALOG_ROUTE = '/api/marketplace/catalog';

/**
 * O catálogo público, um só para o site inteiro. Cada tela que o usa pede `load()` ao abrir: na primeira vez espera a
 * resposta; depois, mostra o que já tem enquanto busca de novo, para o que o Admin mudou aparecer sem recarregar o site.
 */
@Injectable({ providedIn: 'root' })
export class CatalogStore {
  private readonly http = inject(HttpClient);
  private readonly state = signal<PublicCatalog | null>(null);
  private readonly failedState = signal(false);
  private pending: Promise<boolean> | null = null;

  readonly categories = computed(() => this.state()?.categories ?? []);
  readonly cities = computed(() => this.state()?.cities ?? []);
  /** Já há o que mostrar. */
  readonly ready = computed(() => this.state() !== null);
  /** A última leitura falhou e não há nada para mostrar no lugar. */
  readonly failed = computed(() => this.failedState() && this.state() === null);

  /** Lê o catálogo; quem pede durante uma leitura espera a mesma. Diz se há catálogo para usar. Nunca lança. */
  load(): Promise<boolean> {
    this.pending ??= this.read().finally(() => {
      this.pending = null;
    });
    return this.pending;
  }

  private async read(): Promise<boolean> {
    this.failedState.set(false);
    try {
      this.state.set(await firstValueFrom(this.http.get<PublicCatalog>(CATALOG_ROUTE)));
    } catch {
      this.failedState.set(true);
    }
    return this.state() !== null;
  }
}
