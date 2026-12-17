import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  inject,
  viewChild,
} from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { ADJUSTMENT_SHORTCUTS, VerificationDesk } from './verification-desk';
import { NOTE_MAX_LENGTH } from './verification.models';

/**
 * O pedido de ajuste (quadros aprovados em 2026-12-17): o motivo que a pessoa lê no Perfil, com quatro atalhos
 * para os motivos comuns, o campo de até 300 caracteres com a contagem e os botões. No computador vive dentro do
 * cadastro, no lugar de "Aprovar"/"Pedir ajuste"; no celular, dentro de uma folha. O campo não muda de cor no foco.
 */
@Component({
  selector: 'zf-adjust-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice],
  host: { class: 'flex flex-col gap-3.5' },
  template: `
    <h2 id="adjust-title" class="m-0 text-xl font-extrabold tracking-[-0.02em] md:text-[17px]">
      Pedir ajuste
    </h2>
    <p class="text-ink-muted m-0 text-sm leading-normal">
      A pessoa lê este motivo no Perfil e envia as fotos de novo. Diga qual foto precisa mudar e por
      quê.
    </p>
    <div class="flex flex-wrap gap-2" role="group" aria-label="Motivos comuns">
      @for (shortcut of shortcuts; track shortcut.label; let i = $index) {
        <button
          type="button"
          class="bg-chip text-on-chip border-line h-[34px] cursor-pointer rounded-[17px] border px-3.5 text-[13px] font-bold"
          (click)="desk.addShortcut(i)"
        >
          {{ shortcut.label }}
        </button>
      }
    </div>
    <div class="flex flex-col gap-2">
      <label for="adjust-note" class="text-sm font-bold">Motivo do ajuste</label>
      <textarea
        #field
        id="adjust-note"
        rows="4"
        [attr.maxlength]="max"
        [value]="desk.note()"
        [attr.aria-invalid]="desk.noteError() ? 'true' : null"
        [attr.aria-describedby]="desk.noteError() ? 'adjust-error adjust-count' : 'adjust-count'"
        class="bg-surface text-ink box-border min-h-[104px] w-full resize-none rounded-xl border p-3.5 text-[15px] leading-normal md:min-h-28"
        [class]="desk.noteError() ? 'border-danger' : 'border-field-line'"
        (input)="onInput($event)"
      ></textarea>
      <span id="adjust-count" class="text-ink-muted self-end text-[13px]"
        >{{ desk.note().length }} de {{ max }}</span
      >
      @if (desk.noteError(); as error) {
        <zf-notice kind="error" id="adjust-error">{{ error }}</zf-notice>
      }
    </div>
    @if (desk.decisionError(); as error) {
      <zf-notice kind="error">{{ error }}</zf-notice>
    }
    <div class="flex flex-col gap-2.5 md:flex-row md:flex-wrap">
      <button
        type="button"
        zfButton="compact"
        class="h-[52px] w-full gap-2 text-[15px] md:h-12 md:w-auto"
        [attr.aria-busy]="desk.busy() ? 'true' : null"
        (click)="desk.sendAdjustment()"
      >
        <zf-icon name="pencil" [size]="18" [strokeWidth]="2.2" />
        Enviar pedido de ajuste
      </button>
      <button
        type="button"
        zfButton="outline"
        class="h-[52px] w-full md:h-12 md:w-auto"
        (click)="desk.closeAdjustment()"
      >
        Cancelar
      </button>
    </div>
  `,
})
export class AdjustForm {
  protected readonly desk = inject(VerificationDesk);
  protected readonly shortcuts = ADJUSTMENT_SHORTCUTS;
  protected readonly max = NOTE_MAX_LENGTH;

  private readonly field = viewChild.required<ElementRef<HTMLTextAreaElement>>('field');

  constructor() {
    // Abriu o pedido: o cursor já está no motivo, para quem usa o teclado ou o leitor de tela.
    afterNextRender(() => {
      this.field().nativeElement.focus();
    });
  }

  protected onInput(event: Event): void {
    this.desk.setNote((event.target as HTMLTextAreaElement).value);
  }
}
