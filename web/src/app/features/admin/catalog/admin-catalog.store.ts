import { Injectable, computed, inject, signal } from '@angular/core';
import { AdminCatalogApi } from './admin-catalog.api';
import { AdminCatalog } from './admin-catalog.models';

type Phase = 'loading' | 'ready' | 'failed';

/**
 * O catálogo do painel, um só para as telas do Admin: "Serviços e cidades" o muda, e a Verificação o usa para dizer os
 * nomes do que cada profissional escolheu (inclusive o que está desligado, que o catálogo público não conta).
 */
@Injectable({ providedIn: 'root' })
export class AdminCatalogStore {
  private readonly api = inject(AdminCatalogApi);
  private readonly state = signal<AdminCatalog | null>(null);
  private readonly phaseState = signal<Phase>('loading');

  readonly catalog = this.state.asReadonly();
  readonly phase = this.phaseState.asReadonly();
  /** A leitura terminou, bem ou mal: já dá para mostrar os nomes (ou os códigos, se ela falhou). */
  readonly settled = computed(() => this.state() !== null || this.phaseState() === 'failed');

  /** Lê o catálogo de novo; enquanto isso, o que já se tem continua na tela. Nunca lança. */
  async load(): Promise<void> {
    if (this.state() === null) {
      this.phaseState.set('loading');
    }
    try {
      this.set(await this.api.get());
    } catch {
      if (this.state() === null) {
        this.phaseState.set('failed');
      }
    }
  }

  /** O catálogo que o servidor devolveu depois de uma mudança. */
  set(catalog: AdminCatalog): void {
    this.state.set(catalog);
    this.phaseState.set('ready');
  }
}
