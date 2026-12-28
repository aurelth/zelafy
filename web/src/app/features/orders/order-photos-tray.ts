import { computed, signal } from '@angular/core';
import { imageFileProblem } from '../../shared/util/image-file';
import { PhotoFiles } from '../../shared/util/photo-files';
import { ORDER_LIMITS } from './order.models';

/** Uma foto do pedido, ainda na tela: sendo preparada, pronta (`url` e `blob`) ou com o que a impede de ir. */
export interface TrayPhoto {
  readonly id: number;
  readonly url: string | null;
  readonly blob: Blob | null;
  readonly problem: 'size' | 'type' | null;
}

const PROBLEMS = {
  size: 'Uma foto tem mais de 10 MB. Tire e escolha outra.',
  type: 'Um arquivo não é uma foto JPG ou PNG. Tire e escolha outra.',
} as const;

/** As fotos escolhidas para o pedido. Cada uma é encolhida e limpa no próprio navegador, assim que é escolhida. */
export class OrderPhotosTray {
  private readonly items = signal<readonly TrayPhoto[]>([]);
  private work: Promise<unknown> = Promise.resolve();
  private nextId = 0;

  readonly photos = this.items.asReadonly();
  readonly full = computed(() => this.items().length >= ORDER_LIMITS.photos);
  /** A pessoa escolheu mais fotos do que cabem: as primeiras ficaram. */
  readonly leftOut = signal(false);
  readonly problem = computed(() => {
    const bad = this.items().find((photo) => photo.problem !== null)?.problem;
    return bad ? PROBLEMS[bad] : null;
  });

  constructor(private readonly files: PhotoFiles) {}

  add(chosen: readonly File[]): void {
    const room = ORDER_LIMITS.photos - this.items().length;
    this.leftOut.set(chosen.length > room);
    for (const file of chosen.slice(0, room)) {
      const photo: TrayPhoto = {
        id: this.nextId++,
        url: null,
        blob: null,
        problem: imageFileProblem(file),
      };
      this.items.update((items) => [...items, photo]);
      if (photo.problem === null) {
        this.work = Promise.all([this.work, this.prepare(photo.id, file)]);
      }
    }
  }

  remove(id: number): void {
    const url = this.items().find((photo) => photo.id === id)?.url;
    if (url) {
      URL.revokeObjectURL(url);
    }
    this.items.update((items) => items.filter((photo) => photo.id !== id));
    this.leftOut.set(false);
  }

  clear(): void {
    this.items().forEach(({ id }) => {
      this.remove(id);
    });
  }

  /** Espera as fotos que ainda estão sendo preparadas. */
  async settle(): Promise<void> {
    await this.work;
  }

  blobs(): readonly Blob[] {
    return this.items()
      .map((photo) => photo.blob)
      .filter((blob) => blob !== null);
  }

  private async prepare(id: number, file: File): Promise<void> {
    const ready = await this.shrink(file).catch(() => null);
    if (!this.items().some((photo) => photo.id === id)) {
      return;
    }
    const change: Partial<TrayPhoto> = ready
      ? { blob: ready, url: URL.createObjectURL(ready) }
      : { problem: 'type' };
    this.items.update((items) =>
      items.map((photo) => (photo.id === id ? { ...photo, ...change } : photo)),
    );
  }

  private async shrink(file: File): Promise<Blob> {
    const photo = await this.files.open(file);
    try {
      return await this.files.fit(photo, ORDER_LIMITS.photoSide);
    } finally {
      this.files.close(photo);
    }
  }
}
