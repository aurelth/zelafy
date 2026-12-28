import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Icon } from '../../shared/ui/icon/icon';
import { Photo, PhotoZoom, ZoomPhoto } from '../../shared/ui/photo-zoom/photo-zoom';

/** Lê uma foto do pedido pela posição, de 1 em diante. */
export type ReadPhoto = (position: number) => Promise<Blob>;

/**
 * As fotos de um pedido, em miniatura; tocar numa abre a janela de ampliar. A rota das fotos pede o token, então cada uma vem
 * como bytes e vira um endereço local, desfeito ao sair da página.
 */
@Component({
  selector: 'zf-order-gallery',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, PhotoZoom],
  host: { class: 'flex flex-wrap gap-3' },
  template: `
    @for (item of items(); track item.type) {
      <button
        type="button"
        class="border-line bg-surface-soft text-link flex size-[92px] cursor-pointer items-center justify-center overflow-hidden rounded-[14px] border p-0"
        [attr.aria-label]="'Ampliar a foto ' + item.type"
        (click)="enlarged.set(item.type)"
      >
        @if (item.photo?.state === 'ready') {
          <img [src]="urlOf(item)" alt="" class="size-full object-cover" />
        } @else {
          <zf-icon name="image" [size]="28" />
        }
      </button>
    }
    @if (enlarged(); as current) {
      <zf-photo-zoom
        [photos]="items()"
        [current]="current"
        (picked)="enlarged.set($event)"
        (retry)="load($event)"
        (closed)="enlarged.set(null)"
      />
    }
  `,
})
export class OrderGallery {
  readonly count = input.required<number>();
  readonly read = input.required<ReadPhoto>();

  private readonly photos = signal<readonly Photo[]>([]);
  private closed = false;

  protected readonly enlarged = signal<string | null>(null);
  protected readonly items = computed<readonly ZoomPhoto[]>(() =>
    this.photos().map((photo, index) => ({
      type: `${index + 1}`,
      title: `Foto ${index + 1} do pedido`,
      meta: null,
      photo,
    })),
  );

  constructor() {
    effect(() => {
      const count = this.count();
      untracked(() => {
        this.release();
        this.photos.set(Array.from({ length: count }, () => ({ state: 'loading' })));
        this.items().forEach(({ type }) => void this.load(type));
      });
    });
    inject(DestroyRef).onDestroy(() => {
      this.closed = true;
      this.release();
    });
  }

  protected urlOf({ photo }: ZoomPhoto): string | null {
    return photo?.state === 'ready' ? photo.url : null;
  }

  protected async load(type: string): Promise<void> {
    this.put(type, { state: 'loading' });
    const file = await this.read()(Number(type)).catch(() => null);
    if (!this.closed) {
      this.put(
        type,
        file === null ? { state: 'failed' } : { state: 'ready', url: URL.createObjectURL(file) },
      );
    }
  }

  private put(type: string, photo: Photo): void {
    this.photos.update((photos) =>
      photos.map((old, index) => (`${index + 1}` === type ? photo : old)),
    );
  }

  private release(): void {
    this.items().forEach((item) => {
      const url = this.urlOf(item);
      if (url) {
        URL.revokeObjectURL(url);
      }
    });
  }
}
