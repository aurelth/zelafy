import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), textarea:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

/**
 * `card`: a janela pequena de confirmar e escrever; `large`: a da foto ampliada; `crop`: a do recorte da foto de perfil.
 * As duas últimas ocupam a tela toda no celular.
 */
export type OverlaySize = 'card' | 'large' | 'crop';

const PANEL =
  'bg-surface text-ink border-line flex w-full flex-col overflow-y-auto shadow-[var(--zf-popup-shadow)] outline-none md:rounded-[20px]';

const PANELS: Readonly<Record<OverlaySize, string>> = {
  card: `${PANEL} max-h-full gap-3.5 rounded-t-[24px] border px-5 pt-3 pb-6 md:w-[460px] md:max-w-full md:gap-4 md:p-7`,
  crop: `${PANEL} h-full gap-[18px] pt-4 pb-[max(24px,env(safe-area-inset-bottom))] md:h-auto md:max-h-full md:w-[460px] md:max-w-full md:border md:p-6`,
  large: `${PANEL} h-full md:h-[820px] md:max-h-full md:max-w-[1080px] md:border`,
};

/**
 * A janela por cima da tela (quadros aprovados em 2026-12-17): no computador, uma janela no centro; no celular, uma
 * folha que sobe do pé da tela. Fundo escurecido, `role="dialog"` com título ligado por `labelledBy`, Esc e o toque
 * no fundo fecham (`dismissed`), o Tab não sai da janela e, ao fechar, o foco volta para onde estava. A página
 * de trás não rola enquanto a janela está aberta.
 */
@Component({
  selector: 'zf-overlay',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="bg-scrim fixed inset-0 z-50 flex items-end justify-center md:items-center md:p-4"
      (pointerdown)="onPress($event)"
      (click)="onBackdrop($event)"
      (keydown)="onKey($event)"
      role="presentation"
    >
      <div
        #panel
        role="dialog"
        aria-modal="true"
        tabindex="-1"
        [attr.aria-labelledby]="labelledBy()"
        [class]="panelClass()"
      >
        @if (size() === 'card') {
          <span
            class="bg-line mx-auto h-1 w-10 flex-none rounded-sm md:hidden"
            aria-hidden="true"
          ></span>
        }
        <ng-content />
      </div>
    </div>
  `,
})
export class Overlay {
  /** O id do título dentro da janela, que dá nome a ela para o leitor de tela. */
  readonly labelledBy = input.required<string>();
  readonly size = input<OverlaySize>('card');
  readonly dismissed = output();

  protected readonly panelClass = computed(() => PANELS[this.size()]);
  /** O toque começou dentro da janela: soltar do lado de fora (arrastando a foto, marcando um texto) não a fecha. */
  private pressedInside = false;

  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');
  private readonly doc = inject(DOCUMENT);

  constructor() {
    const opener = this.doc.activeElement instanceof HTMLElement ? this.doc.activeElement : null;
    const previousOverflow = this.doc.body.style.overflow;
    this.doc.body.style.overflow = 'hidden';
    afterNextRender(() => {
      const panel = this.panel().nativeElement;
      if (!panel.contains(this.doc.activeElement)) {
        panel.focus();
      }
    });
    inject(DestroyRef).onDestroy(() => {
      this.doc.body.style.overflow = previousOverflow;
      opener?.focus();
    });
  }

  protected onPress(event: PointerEvent): void {
    this.pressedInside = event.target !== event.currentTarget;
  }

  protected onBackdrop(event: MouseEvent): void {
    const pressedInside = this.pressedInside;
    this.pressedInside = false;
    if (event.target === event.currentTarget && !pressedInside) {
      this.dismissed.emit();
    }
  }

  protected onKey(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.dismissed.emit();
      return;
    }
    if (event.key !== 'Tab') {
      return;
    }
    const panel = this.panel().nativeElement;
    const items = [...panel.querySelectorAll<HTMLElement>(FOCUSABLE)];
    if (items.length === 0) {
      event.preventDefault();
      return;
    }
    const first = items[0];
    const last = items[items.length - 1];
    const active = this.doc.activeElement;
    if (event.shiftKey && (active === first || active === panel)) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }
}
