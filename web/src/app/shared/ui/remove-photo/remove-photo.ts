import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Notice } from '../notice/notice';
import { Overlay } from '../overlay/overlay';

/** O que dizer quando a remoção não chegou ao servidor: a janela continua aberta para tentar de novo. */
export const REMOVE_FAILED =
  'Não conseguimos remover a foto agora. Confira sua conexão e tente de novo.';

/**
 * A janela que confirma antes de tirar uma foto de perfil (quadro aprovado em 2026-12-26). É a mesma para a própria pessoa
 * e para a equipe no painel; o título e o que acontece depois são de quem usa.
 */
@Component({
  selector: 'zf-remove-photo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Notice, Overlay],
  host: { class: 'contents' },
  template: `
    <zf-overlay labelledBy="remove-photo-title" (dismissed)="closed.emit()">
      <h2
        id="remove-photo-title"
        class="m-0 text-[22px] leading-[1.2] font-extrabold tracking-[-0.02em]"
      >
        {{ title() }}
      </h2>
      <p class="text-ink-muted m-0 text-[15px] leading-normal"><ng-content /></p>
      @if (failed()) {
        <zf-notice kind="error">{{ failure }}</zf-notice>
      }
      <div class="flex gap-2.5">
        <button
          zfButton="outline"
          type="button"
          class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
          (click)="closed.emit()"
        >
          Manter foto
        </button>
        <button
          zfButton
          type="button"
          class="bg-remove text-on-remove min-w-0 flex-1 font-extrabold"
          [attr.aria-busy]="busy() ? 'true' : null"
          (click)="confirmed.emit()"
        >
          Remover
        </button>
      </div>
    </zf-overlay>
  `,
})
export class RemovePhoto {
  readonly title = input.required<string>();
  readonly busy = input(false);
  readonly failed = input(false);

  readonly confirmed = output();
  readonly closed = output();

  protected readonly failure = REMOVE_FAILED;
}
