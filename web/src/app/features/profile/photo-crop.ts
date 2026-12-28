import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Overlay } from '../../shared/ui/overlay/overlay';
import { PhotoGestures } from '../../shared/util/photo-gestures';
import {
  Crop,
  ZoomRange,
  ZoomView,
  covering,
  cropOf,
  hold,
  zoomStep,
} from '../../shared/util/zoom-view';
import { OpenedPhoto } from '../../shared/util/photo-files';

/** O diâmetro do círculo na tela, igual no computador e no celular. */
const CIRCLE = 280;
const ZOOM: ZoomRange = { max: 3, step: 0.25 };
/** Como a foto abre: um pouco ampliada e mais para baixo, porque o rosto costuma estar na metade de cima. */
const START: ZoomView = { zoom: 1.25, x: 0, y: 24 };
/** Quanto cada seta do teclado anda na foto. */
const KEY_PAN = 10;

const SQUARE =
  'border-line bg-surface text-ink flex size-11 flex-none cursor-pointer items-center justify-center rounded-xl border p-0';

/**
 * A janela "Ajuste a foto" (quadros aprovados em 2026-12-26): a foto escolhida atrás de um círculo, para arrastar até o
 * rosto ficar no lugar, e o tamanho de 100% a 300% pela barra, pelos botões, pela roda ou por dois dedos. O
 * círculo nunca fica com um pedaço vazio. No celular, ocupa a tela toda. No teclado, as setas movem a foto.
 */
@Component({
  selector: 'zf-photo-crop',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Overlay],
  host: { class: 'contents' },
  template: `
    <zf-overlay size="crop" labelledBy="crop-title" (dismissed)="closed.emit()">
      <div class="flex items-start justify-between gap-3 max-md:pr-4 max-md:pl-5">
        <div class="flex flex-col gap-1">
          <h2
            id="crop-title"
            class="m-0 text-[22px] leading-[1.2] font-extrabold tracking-[-0.02em]"
          >
            Ajuste a foto
          </h2>
          <span id="crop-help" class="text-ink-muted text-sm leading-normal"
            >Arraste para posicionar o rosto no círculo.</span
          >
        </div>
        <button type="button" aria-label="Fechar" [class]="square" (click)="closed.emit()">
          <zf-icon name="x" [size]="20" [strokeWidth]="2" />
        </button>
      </div>

      <div
        data-stage
        role="group"
        tabindex="0"
        aria-label="Posição da foto. Use as setas do teclado para mover."
        class="bg-panel focus-visible:outline-link relative min-h-[300px] touch-none overflow-hidden select-none focus-visible:outline-3 focus-visible:outline-offset-2 max-md:flex-1 md:h-[300px] md:flex-none md:rounded-2xl"
        [class]="gestures.dragging() ? 'cursor-grabbing' : 'cursor-grab'"
        (pointerdown)="gestures.down($event)"
        (pointermove)="gestures.move($event)"
        (pointerup)="gestures.up($event)"
        (pointercancel)="gestures.up($event)"
        (wheel)="gestures.wheel($event)"
        (keydown)="onKey($event)"
      >
        <img
          [src]="photo().url"
          alt="Foto escolhida"
          draggable="false"
          class="absolute top-1/2 left-1/2 max-w-none bg-white"
          [style.width.px]="base().width"
          [style.height.px]="base().height"
          [style.transform]="transform()"
        />
        <span
          aria-hidden="true"
          class="pointer-events-none absolute top-1/2 left-1/2 -mt-[140px] -ml-[140px] size-[280px] rounded-full shadow-[0_0_0_1000px_rgba(7,11,45,0.62),inset_0_0_0_3px_#ffffff]"
        ></span>
      </div>

      <div class="flex items-center gap-3 max-md:px-5">
        <button type="button" aria-label="Diminuir" [class]="square" (click)="step(-1)">
          <zf-icon name="minus" [size]="20" [strokeWidth]="2" />
        </button>
        <input
          type="range"
          aria-label="Tamanho da foto"
          min="100"
          max="300"
          step="5"
          class="accent-brand m-0 h-11 min-w-0 flex-1 cursor-pointer dark:accent-[var(--zf-link)]"
          [attr.aria-valuetext]="percent() + '%'"
          [value]="percent()"
          (input)="slide($event)"
        />
        <button type="button" aria-label="Aumentar" [class]="square" (click)="step(1)">
          <zf-icon name="plus" [size]="20" [strokeWidth]="2" />
        </button>
      </div>

      <div class="flex gap-2.5 max-md:px-5">
        <button
          zfButton="outline"
          type="button"
          class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
          (click)="closed.emit()"
        >
          Cancelar
        </button>
        <button
          zfButton
          type="button"
          class="min-w-0 flex-1 font-extrabold"
          (click)="saved.emit(crop())"
        >
          Salvar foto
        </button>
      </div>
    </zf-overlay>
  `,
})
export class PhotoCrop {
  readonly photo = input.required<OpenedPhoto>();

  /** O pedaço da foto original que ficou no círculo. */
  readonly saved = output<Crop>();
  readonly closed = output();

  protected readonly square = SQUARE;

  /** O tamanho da foto em 100%: o menor que ainda cobre o círculo. */
  protected readonly base = computed(() =>
    covering(this.photo().size, { width: CIRCLE, height: CIRCLE }),
  );
  private readonly wanted = signal(START);
  private readonly view = computed(() =>
    hold(this.wanted(), this.base(), { width: CIRCLE, height: CIRCLE }),
  );
  protected readonly gestures = new PhotoGestures({
    view: this.view,
    show: (view) => {
      this.wanted.set(view);
    },
    maxZoom: ZOOM.max,
  });

  protected readonly percent = computed(() => Math.round(this.view().zoom * 100));
  protected readonly crop = computed(() => cropOf(this.view(), this.photo().size, CIRCLE));
  protected readonly transform = computed(() => {
    const { zoom, x, y } = this.view();
    return `translate(calc(-50% + ${x}px), calc(-50% + ${y}px)) scale(${zoom})`;
  });

  protected step(direction: 1 | -1): void {
    this.gestures.zoom(zoomStep(this.view().zoom, direction, ZOOM));
  }

  protected slide(event: Event): void {
    this.gestures.zoom(Number((event.target as HTMLInputElement).value) / 100);
  }

  protected onKey(event: KeyboardEvent): void {
    if (this.gestures.arrow(event.key, KEY_PAN)) {
      event.preventDefault();
    }
  }
}
