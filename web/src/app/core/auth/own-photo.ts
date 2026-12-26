import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { AuthStore } from './auth.store';
import { ProfilePhotoApi } from './profile-photo.api';

/**
 * A foto de quem entrou, pronta para um `<img>`: baixada uma vez com a sessão e mostrada por um endereço local em
 * todos os lugares (cabeçalho, Perfil, painel). Muda sozinha quando o `photoId` da pessoa muda e some quando ela sai.
 * Sem foto, ou enquanto ela não chega, `url` é nulo e valem as iniciais.
 */
@Injectable({ providedIn: 'root' })
export class OwnPhoto {
  private readonly auth = inject(AuthStore);
  private readonly api = inject(ProfilePhotoApi);

  private readonly current = signal<string | null>(null);
  readonly url = this.current.asReadonly();
  /** De qual foto é o que está na tela (ou o que está vindo). */
  private photoId: string | null = null;

  constructor() {
    effect(() => {
      const photoId = this.auth.user()?.photoId ?? null;
      untracked(() => {
        if (photoId !== this.photoId) {
          void this.load(photoId);
        }
      });
    });
  }

  /** A foto que a pessoa acabou de salvar já está aqui: mostra na hora, sem baixar de volta. */
  use(photoId: string | null, photo: Blob): void {
    this.photoId = photoId;
    this.show(photo);
  }

  private async load(photoId: string | null): Promise<void> {
    this.photoId = photoId;
    this.show(null);
    if (photoId === null) {
      return;
    }
    const photo = await this.api.get().catch(() => null);
    if (photoId === this.photoId) {
      this.show(photo);
    }
  }

  private show(photo: Blob | null): void {
    const old = this.current();
    this.current.set(photo === null ? null : URL.createObjectURL(photo));
    if (old !== null) {
      URL.revokeObjectURL(old);
    }
  }
}
