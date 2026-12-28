import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { IMAGE_TYPES_ACCEPTED, takeFiles } from '../../shared/util/image-file';
import { OrderDraft } from './order-draft';

/** "Fotos": as escolhidas, cada uma com o X de tirar, e o quadrado de adicionar enquanto couber. */
@Component({
  selector: 'zf-order-photos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Notice],
  host: { class: 'flex flex-col gap-3' },
  template: `
    <div class="flex flex-col gap-0.5">
      <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">Fotos</h2>
      <span class="text-ink-muted text-[13px] leading-[1.4]"
        >Opcional. Até 5 fotos, JPG ou PNG, até 10 MB cada.</span
      >
    </div>
    <div class="flex flex-wrap gap-3.5 pt-1.5">
      @for (photo of draft.tray.photos(); track photo.id; let n = $index) {
        <span
          class="bg-surface-soft relative box-border flex size-[92px] items-center justify-center rounded-[14px] border-[1.5px]"
          [class]="photo.problem ? 'border-danger text-danger' : 'border-line text-link'"
        >
          @if (photo.url; as url) {
            <img
              [src]="url"
              [alt]="'Foto ' + (n + 1)"
              class="size-full rounded-[12px] object-cover"
            />
          } @else {
            <zf-icon
              [name]="photo.problem ? 'alert' : 'image'"
              [size]="photo.problem ? 26 : 28"
              [class.animate-pulse]="!photo.problem"
            />
          }
          <button
            type="button"
            class="absolute -top-3 -right-3 flex size-11 cursor-pointer items-center justify-center rounded-full"
            [attr.aria-label]="'Tirar a foto ' + (n + 1)"
            (click)="draft.tray.remove(photo.id)"
          >
            <span
              class="border-line bg-surface text-ink-muted flex size-7 items-center justify-center rounded-full border"
            >
              <zf-icon name="x" [size]="14" [strokeWidth]="2.4" />
            </span>
          </button>
        </span>
      }
      @if (!draft.tray.full()) {
        <label
          class="border-field-line bg-surface text-link has-focus-visible:outline-link relative box-border flex size-[92px] cursor-pointer flex-col items-center justify-center gap-1 rounded-[14px] border-2 border-dashed text-xs font-bold has-focus-visible:outline-3 has-focus-visible:outline-offset-2"
        >
          <input
            type="file"
            multiple
            aria-label="Adicionar fotos"
            class="absolute inset-0 size-full cursor-pointer opacity-0"
            [accept]="accept"
            (change)="add($event)"
          />
          <zf-icon name="plus" [size]="22" />
          Adicionar
        </label>
      }
    </div>
    @if (draft.tray.leftOut()) {
      <span role="status" class="text-ink-muted text-[13px] leading-[1.4]"
        >São até 5 fotos: as outras ficaram de fora.</span
      >
    }
    @if (draft.tray.problem(); as text) {
      <zf-notice kind="error">{{ text }}</zf-notice>
    }
  `,
})
export class OrderPhotos {
  protected readonly draft = inject(OrderDraft);
  protected readonly accept = IMAGE_TYPES_ACCEPTED.join(',');

  protected add(event: Event): void {
    this.draft.tray.add(takeFiles(event));
  }
}
