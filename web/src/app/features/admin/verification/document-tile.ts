import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon, IconName } from '../../../shared/ui/icon/icon';
import { DocumentSlot } from '../../atender/atender-catalog';
import { DocumentType } from '../../atender/professional-profile.models';
import { Photo } from '../../../shared/ui/photo-zoom/photo-zoom';

/** O ícone que ocupa o quadrado enquanto a foto não chegou (os desenhos dos quadros aprovados). */
const ICONS: Readonly<Record<DocumentType, IconName>> = {
  'id-front': 'id-front',
  'id-back': 'id-back',
  selfie: 'selfie',
  'proof-of-address': 'residence',
};

/**
 * Um dos quatro documentos do cadastro: o quadrado com a foto (ou o ícone, enquanto ela carrega ou se não
 * carregou), o nome do documento, o arquivo com o tamanho e a ação "Ampliar". A foto abre na
 * janela de zoom (`PhotoZoom`). No celular (`compact`) o quadrado é menor e a ação é o toque na própria foto.
 */
@Component({
  selector: 'zf-document-tile',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: { class: 'flex min-w-0 flex-1 flex-col gap-2' },
  template: `
    <button
      type="button"
      class="bg-info text-link dark:bg-surface-soft flex w-full cursor-pointer items-center justify-center overflow-hidden rounded-[14px] p-0"
      [class]="compact() ? 'h-[110px]' : 'h-[150px]'"
      [attr.aria-label]="'Ampliar: ' + slot().title"
      [attr.aria-disabled]="ready() ? null : 'true'"
      (click)="onTile()"
    >
      @if (url(); as src) {
        <img [src]="src" alt="" class="size-full object-contain" />
      } @else {
        <zf-icon [name]="icon()" [size]="34" [strokeWidth]="1.7" />
      }
    </button>
    <span class="text-[13px] leading-[1.3] font-bold">{{ slot().title }}</span>
    @if (meta()) {
      <span class="text-ink-muted text-xs leading-[1.3]">{{ meta() }}</span>
    }
    @switch (photo()?.state) {
      @case ('ready') {
        @if (!compact()) {
          <button
            type="button"
            class="text-link flex w-fit cursor-pointer items-center gap-1.5 text-[13px] font-bold"
            (click)="expand.emit()"
          >
            <zf-icon name="expand" [size]="16" [strokeWidth]="2" />
            Ampliar
          </button>
        }
      }
      @case ('failed') {
        <button
          type="button"
          class="text-link flex w-fit cursor-pointer items-center gap-1.5 text-[13px] font-bold"
          (click)="retry.emit()"
        >
          <zf-icon name="refresh" [size]="16" [strokeWidth]="2" />
          Não carregou. Tentar de novo
        </button>
      }
      @case ('loading') {
        <span class="text-ink-muted text-[13px]" role="status">Carregando a foto…</span>
      }
    }
  `,
})
export class DocumentTile {
  readonly slot = input.required<DocumentSlot>();
  /** "IMG_2041.jpg · 2,4 MB"; vazio se a pessoa não enviou este documento. */
  readonly meta = input<string | null>(null);
  readonly photo = input<Photo | undefined>(undefined);
  readonly compact = input(false);

  readonly expand = output();
  readonly retry = output();

  protected readonly icon = computed(() => ICONS[this.slot().type]);
  protected readonly ready = computed(() => this.photo()?.state === 'ready');
  protected readonly url = computed(() => {
    const photo = this.photo();
    return photo?.state === 'ready' ? photo.url : null;
  });

  protected onTile(): void {
    if (this.ready()) {
      this.expand.emit();
    }
  }
}
