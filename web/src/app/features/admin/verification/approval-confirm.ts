import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { CONFERENCE_ITEMS, VerificationDesk } from './verification-desk';

/**
 * O que a janela "Aprovar o cadastro de Carlos D.?" diz (quadros aprovados em 2026-12-17): o que muda, que a decisão
 * não se desfaz por aqui e que a conferência está completa. Quem a abre (a página) a põe dentro de um `Overlay`.
 */
@Component({
  selector: 'zf-approval-confirm',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice],
  host: { class: 'flex flex-col gap-3.5 md:gap-4' },
  template: `
    <span
      class="bg-surface-soft text-link flex size-12 items-center justify-center rounded-[14px]"
      aria-hidden="true"
    >
      <zf-icon name="shield" [size]="26" />
    </span>
    <h2 id="confirm-title" class="m-0 text-xl font-extrabold tracking-[-0.02em] md:text-[22px]">
      Aprovar o cadastro de {{ desk.caseData()?.shortName }}?
    </h2>
    <p class="text-ink-muted m-0 text-sm leading-normal md:text-[15px]">
      O perfil passa a aparecer na busca para os clientes. Depois de aprovar, esta decisão não pode
      ser desfeita por aqui.
    </p>
    <p class="m-0 flex items-center gap-2 text-sm font-bold">
      <zf-icon name="check" [size]="18" [strokeWidth]="2.4" />
      Conferência completa: {{ desk.checkedCount() }} de {{ total }} itens marcados
    </p>
    @if (desk.decisionError(); as error) {
      <zf-notice kind="error">{{ error }}</zf-notice>
    }
    <div class="flex flex-col gap-2.5 pt-1 md:flex-row md:flex-wrap">
      <button
        type="button"
        zfButton="compact"
        class="h-[52px] w-full gap-2 text-[15px] md:h-12 md:w-auto"
        [attr.aria-busy]="desk.busy() ? 'true' : null"
        (click)="desk.confirmApproval()"
      >
        <zf-icon name="check" [size]="18" [strokeWidth]="2.2" />
        Aprovar cadastro
      </button>
      <button
        type="button"
        zfButton="outline"
        class="h-[52px] w-full md:h-12 md:w-auto"
        (click)="desk.cancelApproval()"
      >
        Voltar
      </button>
    </div>
  `,
})
export class ApprovalConfirm {
  protected readonly desk = inject(VerificationDesk);
  protected readonly total = CONFERENCE_ITEMS.length;
}
