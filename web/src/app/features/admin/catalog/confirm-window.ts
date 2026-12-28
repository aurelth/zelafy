import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Overlay } from '../../../shared/ui/overlay/overlay';

/**
 * A janela que confirma antes de desligar algo ou de descartar o que foi escrito (desenho aprovado em 2026-12-26), e antes de
 * ligar uma cidade que tem gente esperando (2026-12-28). O conteúdo de dentro vai entre o texto e os botões.
 */
@Component({
  selector: 'zf-confirm-window',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Overlay],
  host: { class: 'contents' },
  template: `
    <zf-overlay labelledBy="confirm-window-title" (dismissed)="kept.emit()">
      <h2 id="confirm-window-title" class="m-0 text-[22px] leading-[1.2] tracking-[-0.02em]">
        {{ title() }}
      </h2>
      <p class="text-ink-muted m-0 text-[15px] leading-normal">{{ text() }}</p>
      <ng-content />
      <div class="flex gap-2.5">
        <button
          type="button"
          zfButton="outline"
          class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
          (click)="kept.emit()"
        >
          {{ keep() }}
        </button>
        <button
          type="button"
          zfButton
          class="min-w-0 flex-1 font-extrabold"
          [attr.aria-busy]="busy() ? 'true' : null"
          (click)="confirmed.emit()"
        >
          {{ confirm() }}
        </button>
      </div>
    </zf-overlay>
  `,
})
export class ConfirmWindow {
  readonly title = input.required<string>();
  readonly text = input.required<string>();
  /** O botão que deixa tudo como está. */
  readonly keep = input.required<string>();
  readonly confirm = input.required<string>();
  readonly busy = input(false);

  readonly confirmed = output();
  readonly kept = output();
}
