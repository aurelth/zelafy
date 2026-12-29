import { ChangeDetectionStrategy, Component, booleanAttribute, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Notice } from '../notice/notice';
import { Overlay } from '../overlay/overlay';

let nextId = 0;

/** A pergunta antes de desfazer alguma coisa: o que acontece, "manter" e o botão vermelho. Esc e o toque fora mantêm. */
@Component({
  selector: 'zf-confirm',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Notice, Overlay],
  template: `
    <zf-overlay [labelledBy]="id" (dismissed)="dismissed.emit()">
      <h2 [id]="id" class="m-0 text-[22px] leading-[1.2] tracking-[-0.02em]">{{ title() }}</h2>
      <p class="text-ink-muted m-0 text-[15px] leading-normal"><ng-content /></p>
      @if (problem(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
      <div class="flex gap-2.5" [class.max-md:flex-col]="stacked()">
        <button
          type="button"
          zfButton="outline"
          class="h-[54px] min-w-0 rounded-[14px] px-0 text-base"
          [class]="grow()"
          (click)="dismissed.emit()"
        >
          {{ keep() }}
        </button>
        <button
          type="button"
          zfButton
          class="bg-remove text-on-remove min-w-0 px-0 font-extrabold"
          [class]="grow()"
          [attr.aria-busy]="busy() ? 'true' : null"
          (click)="confirmed.emit()"
        >
          {{ action() }}
        </button>
      </div>
    </zf-overlay>
  `,
})
export class Confirm {
  protected readonly id = `zf-confirm-${nextId++}`;

  readonly title = input.required<string>();
  readonly action = input.required<string>();
  readonly keep = input('Manter');
  readonly busy = input(false);
  readonly problem = input<string | null>(null);
  /** No celular, um botão embaixo do outro: para textos que não cabem lado a lado. */
  readonly stacked = input(false, { transform: booleanAttribute });
  readonly confirmed = output();
  readonly dismissed = output();

  protected grow(): string {
    return this.stacked() ? 'md:flex-1' : 'flex-1';
  }
}
