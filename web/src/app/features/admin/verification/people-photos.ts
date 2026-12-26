import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { AdminVerificationApi } from './verification.api';

/**
 * As fotos de perfil das pessoas do painel, como endereços locais. Cada foto é baixada uma vez por tela (a fila e o
 * cadastro aberto mostram a mesma) e solta quando a tela fecha. O id muda a cada troca, então uma foto guardada nunca
 * fica velha. A que não carrega deixa as iniciais.
 */
@Injectable()
export class PeoplePhotos {
  private readonly api = inject(AdminVerificationApi);
  private readonly asked = new Set<string>();
  private readonly loaded = signal<Readonly<Record<string, string>>>({});
  readonly urls = this.loaded.asReadonly();
  private closed = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.closed = true;
      Object.values(this.loaded()).forEach((url) => {
        URL.revokeObjectURL(url);
      });
    });
  }

  async load(userId: string, photoId: string): Promise<void> {
    if (this.asked.has(photoId)) {
      return;
    }
    this.asked.add(photoId);
    const photo = await this.api.personPhoto(userId).catch(() => null);
    if (photo !== null && !this.closed) {
      const url = URL.createObjectURL(photo);
      this.loaded.update((urls) => ({ ...urls, [photoId]: url }));
    }
  }
}
