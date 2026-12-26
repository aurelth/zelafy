import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Icon } from '../../../shared/ui/icon/icon';
import { DocumentType } from '../../atender/professional-profile.models';
import { Overlay } from './overlay';
import {
  FIT,
  MAX_ZOOM,
  Point,
  TAP_ZOOM,
  ZoomView,
  fitted,
  hold,
  wheelZoom,
  zoomStep,
  zoomTo,
} from './photo-zoom.view';
import { Photo } from './verification-desk';

/** Uma foto da janela: qual documento é, o arquivo com o tamanho e em que pé está a leitura dela. */
export interface ZoomPhoto {
  readonly type: DocumentType;
  readonly title: string;
  /** "IMG_2041.jpg · 2,4 MB". */
  readonly meta: string | null;
  readonly photo: Photo | undefined;
}

/** Até quantos pixels o dedo pode andar e ainda ser um toque, e não um arrasto. */
const TAP_SLOP = 8;
/** Os dois toques do toque duplo: o tempo máximo entre eles e a distância máxima. */
const DOUBLE_TAP_MS = 350;
const DOUBLE_TAP_REACH = 30;
/** Quanto as setas do teclado andam numa foto ampliada. */
const KEY_PAN = 60;

const ARROWS: Readonly<Record<string, Point>> = {
  ArrowLeft: { x: KEY_PAN, y: 0 },
  ArrowRight: { x: -KEY_PAN, y: 0 },
  ArrowUp: { x: 0, y: KEY_PAN },
  ArrowDown: { x: 0, y: -KEY_PAN },
};

const BUTTON =
  'border-line bg-surface text-ink flex flex-none cursor-pointer items-center justify-center border p-0';
const SQUARE = `${BUTTON} size-11 rounded-xl`;
const ROUND = `${BUTTON} absolute top-1/2 -mt-6 size-12 rounded-full max-md:hidden`;
const OFF = 'aria-disabled:cursor-default aria-disabled:opacity-45';

const distance = (a: Point, b: Point): number => Math.hypot(a.x - b.x, a.y - b.y);

/**
 * A janela do "Ampliar" (quadros aprovados em 2026-12-26): a foto do documento por cima do painel, sem abrir outra
 * aba e sem baixar de novo. No computador é uma janela grande; no celular, a tela toda.
 *
 * O zoom vai de 100% a 400% pelos botões, pela roda do mouse, por dois dedos e pelo toque duplo; ampliada, a foto é
 * arrastada até a borda dela. As setas e as miniaturas trocam de documento sem fechar, e cada foto abre inteira. No
 * teclado: "+", "−" e "0" mudam o zoom, as setas trocam de foto (ou andam na foto ampliada) e Esc fecha.
 */
@Component({
  selector: 'zf-photo-zoom',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Overlay],
  host: { class: 'contents', '(window:resize)': 'settle()' },
  template: `
    <zf-overlay
      size="large"
      labelledBy="zoom-title"
      (dismissed)="closed.emit()"
      (keydown)="onKey($event)"
    >
      <div class="flex items-center justify-between gap-3 py-3.5 pr-3.5 pl-5 md:p-4 md:pl-6">
        <div class="flex min-w-0 flex-col gap-[3px]">
          <h2
            id="zoom-title"
            class="m-0 text-[17px] leading-tight font-extrabold tracking-[-0.02em] md:text-xl"
          >
            {{ shown().title }}
          </h2>
          <span class="text-ink-muted text-xs break-words md:text-[13px]" aria-live="polite">
            {{ position() }}
          </span>
        </div>
        <button type="button" aria-label="Fechar" [class]="square" (click)="closed.emit()">
          <zf-icon name="x" [size]="20" [strokeWidth]="2" />
        </button>
      </div>

      <div class="bg-surface-soft dark:bg-page relative min-h-[180px] flex-1 overflow-hidden">
        @switch (shown().photo?.state) {
          @case ('ready') {
            <div
              #stage
              data-stage
              class="absolute inset-0 touch-none select-none md:p-2.5"
              [class]="cursor()"
              (pointerdown)="onDown($event)"
              (pointermove)="onMove($event)"
              (pointerup)="onUp($event)"
              (pointercancel)="onCancel($event)"
              (wheel)="onWheel($event)"
            >
              <img
                #image
                [src]="url()"
                [alt]="shown().title"
                draggable="false"
                class="size-full object-contain"
                [style.transform]="transform()"
              />
            </div>
          }
          @case ('failed') {
            <div class="flex size-full items-center justify-center p-5">
              <button
                type="button"
                class="text-link flex min-h-11 cursor-pointer items-center gap-1.5 text-[15px] font-bold"
                (click)="retry.emit(shown().type)"
              >
                <zf-icon name="refresh" [size]="18" [strokeWidth]="2" />
                Não carregou. Tentar de novo
              </button>
            </div>
          }
          @default {
            <p
              class="text-ink-muted m-0 flex size-full items-center justify-center text-[15px]"
              role="status"
            >
              Carregando a foto…
            </p>
          }
        }
        <button
          type="button"
          aria-label="Foto anterior"
          [class]="round + ' left-4'"
          (click)="step(-1)"
        >
          <zf-icon name="chevron-left" [size]="20" [strokeWidth]="2" />
        </button>
        <button
          type="button"
          aria-label="Próxima foto"
          [class]="round + ' right-4'"
          (click)="step(1)"
        >
          <zf-icon name="chevron-right" [size]="20" [strokeWidth]="2" />
        </button>
      </div>

      <div
        class="flex flex-col gap-3.5 px-4 pt-4 pb-6 md:flex-row md:flex-wrap md:items-center md:justify-between md:gap-4 md:px-6 md:pb-4"
      >
        <div class="flex items-center justify-between gap-2">
          <button
            type="button"
            aria-label="Foto anterior"
            [class]="square + ' md:hidden'"
            (click)="step(-1)"
          >
            <zf-icon name="chevron-left" [size]="20" [strokeWidth]="2" />
          </button>
          <div
            role="group"
            aria-label="Documentos"
            class="flex min-w-0 flex-1 justify-center gap-2.5 md:gap-3"
          >
            @for (item of photos(); track item.type) {
              <button
                type="button"
                class="bg-info text-link dark:bg-surface-soft ring-offset-surface flex h-[42px] w-[50px] min-w-0 cursor-pointer items-center justify-center overflow-hidden rounded-[10px] p-0 md:h-[54px] md:w-[78px]"
                [class]="
                  item.type === current() ? 'ring-link ring-2 ring-offset-2' : 'ring-line ring-1'
                "
                [attr.aria-label]="'Ver: ' + item.title"
                [attr.aria-current]="item.type === current() ? 'true' : null"
                (click)="picked.emit(item.type)"
              >
                @if (item.photo?.state === 'ready') {
                  <img [src]="urlOf(item)" alt="" class="size-full object-cover" />
                } @else {
                  <zf-icon name="image" [size]="20" [strokeWidth]="1.8" />
                }
              </button>
            }
          </div>
          <button
            type="button"
            aria-label="Próxima foto"
            [class]="square + ' md:hidden'"
            (click)="step(1)"
          >
            <zf-icon name="chevron-right" [size]="20" [strokeWidth]="2" />
          </button>
        </div>

        <div role="group" aria-label="Zoom" class="flex items-center justify-center gap-2">
          <button
            type="button"
            aria-label="Diminuir"
            [class]="square + ' ' + off"
            [attr.aria-disabled]="canShrink() ? null : 'true'"
            (click)="zoomBy(-1)"
          >
            <zf-icon name="minus" [size]="20" [strokeWidth]="2" />
          </button>
          <span class="min-w-14 text-center text-[15px] font-bold" aria-live="polite"
            >{{ percent() }}%</span
          >
          <button
            type="button"
            aria-label="Aumentar"
            [class]="square + ' ' + off"
            [attr.aria-disabled]="canGrow() ? null : 'true'"
            (click)="zoomBy(1)"
          >
            <zf-icon name="plus" [size]="20" [strokeWidth]="2" />
          </button>
          <button
            type="button"
            [class]="
              'border-line bg-surface text-ink h-11 cursor-pointer rounded-xl border px-3.5 text-sm font-bold whitespace-nowrap ' +
              off
            "
            [attr.aria-disabled]="canShrink() ? null : 'true'"
            (click)="fit()"
          >
            Ajustar à tela
          </button>
        </div>
      </div>
    </zf-overlay>
  `,
})
export class PhotoZoom {
  readonly photos = input.required<readonly ZoomPhoto[]>();
  /** O documento que está aberto; quem usa a janela o troca ao ouvir `picked`. */
  readonly current = input.required<DocumentType>();

  readonly picked = output<DocumentType>();
  readonly retry = output<DocumentType>();
  readonly closed = output();

  protected readonly square = SQUARE;
  protected readonly round = ROUND;
  protected readonly off = OFF;

  private readonly stage = viewChild<ElementRef<HTMLElement>>('stage');
  private readonly image = viewChild<ElementRef<HTMLImageElement>>('image');

  /** O zoom e o arrasto da foto aberta: trocar de documento volta à foto inteira. */
  private readonly view = linkedSignal<DocumentType, ZoomView>({
    source: this.current,
    computation: () => FIT,
  });
  private readonly dragging = signal(false);

  private readonly index = computed(() =>
    Math.max(
      0,
      this.photos().findIndex((item) => item.type === this.current()),
    ),
  );
  protected readonly shown = computed(() => this.photos()[this.index()]);
  protected readonly url = computed(() => this.urlOf(this.shown()));
  protected readonly position = computed(() => {
    const place = `${this.index() + 1} de ${this.photos().length}`;
    const meta = this.shown().meta;
    return meta ? `${place} · ${meta}` : place;
  });

  private readonly ready = computed(() => this.shown().photo?.state === 'ready');
  protected readonly percent = computed(() => Math.round(this.view().zoom * 100));
  protected readonly canShrink = computed(() => this.ready() && this.view().zoom > 1);
  protected readonly canGrow = computed(() => this.ready() && this.view().zoom < MAX_ZOOM);
  protected readonly transform = computed(() => {
    const { zoom, x, y } = this.view();
    return `translate(${x}px, ${y}px) scale(${zoom})`;
  });
  protected readonly cursor = computed(() => {
    if (this.view().zoom === 1) {
      return 'cursor-zoom-in';
    }
    return this.dragging() ? 'cursor-grabbing' : 'cursor-grab';
  });

  // O gesto em andamento: os dedos (ou o mouse) encostados e se já andaram.
  private readonly fingers = new Map<number, Point>();
  private pressedAt: Point = { x: 0, y: 0 };
  private moved = false;
  private lastTap: { readonly at: Point; readonly time: number } | null = null;

  protected urlOf(item: ZoomPhoto): string | null {
    return item.photo?.state === 'ready' ? item.photo.url : null;
  }

  // ---- Trocar de foto -----------------------------------------------------------------------------------------

  protected step(direction: 1 | -1): void {
    const photos = this.photos();
    this.picked.emit(photos[(this.index() + direction + photos.length) % photos.length].type);
  }

  // ---- Zoom ---------------------------------------------------------------------------------------------------

  protected zoomBy(direction: 1 | -1): void {
    this.show(zoomTo(this.view(), zoomStep(this.view().zoom, direction)));
  }

  protected fit(): void {
    this.show(FIT);
  }

  /** Mudou o tamanho da janela (ou o celular girou): a foto ampliada não pode ficar fora do espaço. */
  protected settle(): void {
    this.show(this.view());
  }

  private show(view: ZoomView): void {
    const stage = this.stage()?.nativeElement;
    const image = this.image()?.nativeElement;
    if (stage === undefined || image === undefined) {
      return;
    }
    const photo = fitted(
      { width: image.naturalWidth, height: image.naturalHeight },
      { width: image.clientWidth, height: image.clientHeight },
    );
    this.view.set(hold(view, photo, { width: stage.clientWidth, height: stage.clientHeight }));
  }

  private pan(by: Point): void {
    const view = this.view();
    this.show({ ...view, x: view.x + by.x, y: view.y + by.y });
  }

  /** Um ponto da tela medido a partir do centro do espaço da foto, como a conta do zoom espera. */
  private fromCenter(point: Point, stage: HTMLElement): Point {
    const box = stage.getBoundingClientRect();
    return { x: point.x - box.left - box.width / 2, y: point.y - box.top - box.height / 2 };
  }

  protected onWheel(event: WheelEvent): void {
    event.preventDefault();
    // Alguns navegadores contam a roda em linhas, e não em pixels.
    const delta = event.deltaMode === WheelEvent.DOM_DELTA_LINE ? event.deltaY * 16 : event.deltaY;
    const at = this.fromCenter(
      { x: event.clientX, y: event.clientY },
      event.currentTarget as HTMLElement,
    );
    this.show(zoomTo(this.view(), wheelZoom(this.view().zoom, delta, event.ctrlKey), at));
  }

  // ---- Arrastar, dois dedos e toque duplo ---------------------------------------------------------------------

  protected onDown(event: PointerEvent): void {
    if (event.isPrimary) {
      // O primeiro dedo começa um gesto novo, mesmo que o fim do anterior tenha se perdido.
      this.fingers.clear();
    }
    if (event.button !== 0 || this.fingers.size === 2) {
      return;
    }
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    this.moved = this.fingers.size > 0;
    this.pressedAt = { x: event.clientX, y: event.clientY };
    this.fingers.set(event.pointerId, this.pressedAt);
    this.dragging.set(true);
  }

  protected onMove(event: PointerEvent): void {
    const before = this.fingers.get(event.pointerId);
    if (before === undefined) {
      return;
    }
    const now = { x: event.clientX, y: event.clientY };
    this.fingers.set(event.pointerId, now);
    const other = [...this.fingers].find(([id]) => id !== event.pointerId)?.[1];
    if (other !== undefined) {
      this.pinch(before, now, other, event.currentTarget as HTMLElement);
      return;
    }
    this.moved ||= distance(this.pressedAt, now) > TAP_SLOP;
    if (this.moved) {
      this.pan({ x: now.x - before.x, y: now.y - before.y });
    }
  }

  /** Um dos dois dedos andou: o zoom segue a distância entre eles, e a foto segue o ponto do meio. */
  private pinch(before: Point, now: Point, other: Point, stage: HTMLElement): void {
    const ratio = distance(now, other) / Math.max(1, distance(before, other));
    const middle = { x: (before.x + other.x) / 2, y: (before.y + other.y) / 2 };
    const view = zoomTo(this.view(), this.view().zoom * ratio, this.fromCenter(middle, stage));
    this.show({
      ...view,
      x: view.x + (now.x - before.x) / 2,
      y: view.y + (now.y - before.y) / 2,
    });
  }

  protected onUp(event: PointerEvent): void {
    if (!this.release(event) || this.moved) {
      return;
    }
    const at = { x: event.clientX, y: event.clientY };
    const last = this.lastTap;
    const second =
      last !== null &&
      event.timeStamp - last.time <= DOUBLE_TAP_MS &&
      distance(last.at, at) <= DOUBLE_TAP_REACH;
    this.lastTap = second ? null : { at, time: event.timeStamp };
    if (second) {
      const point = this.fromCenter(at, event.currentTarget as HTMLElement);
      this.show(this.view().zoom > 1 ? FIT : zoomTo(FIT, TAP_ZOOM, point));
    }
  }

  protected onCancel(event: PointerEvent): void {
    this.release(event);
  }

  /** O dedo saiu; diz se era o último de um gesto desta foto. */
  private release(event: PointerEvent): boolean {
    const known = this.fingers.delete(event.pointerId);
    if (this.fingers.size > 0) {
      return false;
    }
    this.dragging.set(false);
    return known;
  }

  // ---- Teclado ------------------------------------------------------------------------------------------------

  protected onKey(event: KeyboardEvent): void {
    // Ctrl, Cmd e Alt com "+", "−" ou setas são atalhos do navegador.
    if (event.ctrlKey || event.metaKey || event.altKey || !this.act(event.key)) {
      return;
    }
    event.preventDefault();
  }

  private act(key: string): boolean {
    if (key === '+' || key === '=') {
      this.zoomBy(1);
    } else if (key === '-') {
      this.zoomBy(-1);
    } else if (key === '0') {
      this.fit();
    } else if (key in ARROWS && this.view().zoom > 1) {
      this.pan(ARROWS[key]);
    } else if (key === 'ArrowLeft' || key === 'ArrowRight') {
      this.step(key === 'ArrowRight' ? 1 : -1);
    } else {
      return false;
    }
    return true;
  }
}
