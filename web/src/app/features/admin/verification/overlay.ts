import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), textarea:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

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
        class="bg-surface text-ink border-line flex max-h-full w-full flex-col gap-3.5 overflow-y-auto rounded-t-[24px] border px-5 pt-3 pb-6 shadow-[var(--zf-popup-shadow)] outline-none md:w-[460px] md:max-w-full md:gap-4 md:rounded-[20px] md:p-7"
      >
        <span
          class="bg-line mx-auto h-1 w-10 flex-none rounded-sm md:hidden"
          aria-hidden="true"
        ></span>
        <ng-content />
      </div>
    </div>
  `,
})
export class Overlay {
  /** O id do título dentro da janela, que dá nome a ela para o leitor de tela. */
  readonly labelledBy = input.required<string>();
  readonly dismissed = output();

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

  protected onBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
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
