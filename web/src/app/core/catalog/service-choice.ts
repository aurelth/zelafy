import { computed, signal } from '@angular/core';
import { CatalogStore } from './catalog.store';

/**
 * A categoria e o serviço que a pessoa escolheu para pedir. É o mesmo na Home e no pedido. Guarda os códigos: se o catálogo
 * muda e um deles sai do ar, a escolha some sozinha.
 */
export class ServiceChoice {
  private readonly categoryCode = signal<string | null>(null);
  private readonly serviceCode = signal<string | null>(null);

  readonly category = computed(
    () => this.catalog.categories().find(({ code }) => code === this.categoryCode()) ?? null,
  );
  readonly service = computed(
    () => this.category()?.services.find(({ code }) => code === this.serviceCode()) ?? null,
  );
  /** O código escolhido, mesmo que o catálogo ainda não tenha chegado. */
  readonly code = this.serviceCode.asReadonly();

  constructor(private readonly catalog: CatalogStore) {}

  /** Trocar de categoria esquece o serviço; escolher a mesma não muda nada. */
  chooseCategory(code: string | null): void {
    if (code !== this.categoryCode()) {
      this.categoryCode.set(code);
      this.serviceCode.set(null);
    }
  }

  chooseService(code: string | null): void {
    this.serviceCode.set(code);
  }
}
