import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { LIMITS } from './admin-catalog.models';
import { CatalogDesk } from './catalog-desk';
import { FIXED_FIRST, FIXED_LAST, questionSummary } from './catalog-format';

const ROW =
  'border-line bg-surface flex min-h-[72px] items-center gap-3.5 rounded-[18px] border py-3 pr-3 pl-5';

/**
 * As perguntas que todo pedido faz (desenho aprovado em 2026-12-26), na ordem em que o cliente as vê: as fixas, com o
 * cadeado, e entre elas as que o Admin escreve, logo depois de "Onde vai ser?".
 */
@Component({
  selector: 'zf-common-questions',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, NgTemplateOutlet],
  host: { class: 'flex max-w-[760px] flex-col gap-3' },
  template: `
    <div class="flex flex-wrap items-center justify-between gap-3">
      <p class="text-ink-muted m-0 flex-[1_1_320px] text-sm leading-normal">
        Todo pedido faz estas perguntas, em qualquer serviço. As fixas não saem: o pedido depende
        delas para funcionar.
      </p>
      @if (desk.commonQuestions().length < limits.questionsMax) {
        <button
          type="button"
          zfButton="compact"
          class="h-11 text-sm"
          (click)="desk.askNewQuestion('common')"
        >
          + Adicionar pergunta
        </button>
      }
    </div>
    <ul class="m-0 flex list-none flex-col gap-3 p-0">
      <li [class]="row">
        <ng-container [ngTemplateOutlet]="fixed" [ngTemplateOutletContext]="{ $implicit: first }" />
      </li>
      @for (question of desk.commonQuestions(); track question.id; let index = $index) {
        <li [class]="row">
          <div class="flex min-w-0 flex-1 flex-col gap-[3px]">
            <span class="text-base font-bold break-words">{{ question.text }}</span>
            <span class="text-ink-muted text-[13px] leading-[1.4] break-words">{{
              summary(question)
            }}</span>
          </div>
          <button
            type="button"
            class="flex size-11 flex-none cursor-pointer items-center justify-center rounded-xl"
            [attr.aria-label]="'Editar: ' + question.text"
            (click)="desk.editQuestion('common', index)"
          >
            <zf-icon name="pencil" />
          </button>
        </li>
      }
      @for (item of last; track item.text) {
        <li [class]="row">
          <ng-container
            [ngTemplateOutlet]="fixed"
            [ngTemplateOutletContext]="{ $implicit: item }"
          />
        </li>
      }
    </ul>

    <ng-template #fixed let-item>
      <div class="flex min-w-0 flex-1 flex-col gap-[3px]">
        <span class="text-base font-bold">{{ item.text }}</span>
        <span class="text-ink-muted text-[13px] leading-[1.4]">{{ item.summary }}</span>
      </div>
      <span
        class="bg-chip text-ink-muted mr-2 flex h-7 flex-none items-center gap-1.5 rounded-[14px] px-3 text-xs font-bold"
      >
        <zf-icon name="lock" [size]="14" [strokeWidth]="2" />
        Fixa
      </span>
    </ng-template>
  `,
})
export class CommonQuestions {
  protected readonly desk = inject(CatalogDesk);
  protected readonly limits = LIMITS;
  protected readonly row = ROW;
  protected readonly first = FIXED_FIRST;
  protected readonly last = FIXED_LAST;
  protected readonly summary = questionSummary;
}
