import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { TextField } from '../../../shared/ui/text-field/text-field';
import { LIMITS } from './admin-catalog.models';
import { CatalogDesk } from './catalog-desk';
import { FIXED_FIRST, FIXED_LAST, questionSummary } from './catalog-format';
import { FormHeading } from './form-heading';

/**
 * O formulário de um serviço (desenho aprovado em 2026-12-26): o nome e as perguntas que só ele faz, na ordem. Tudo vale
 * só depois de "Salvar serviço". Embaixo, o que todo pedido também pergunta.
 */
@Component({
  selector: 'zf-service-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, FormHeading, Icon, Notice, TextField],
  host: { class: 'block' },
  template: `
    @let draft = desk.serviceDraft();
    @let saved = desk.openServiceData();
    <form class="flex flex-col gap-5" novalidate (submit)="submit($event)">
      <zf-form-heading
        [title]="saved?.name ?? 'Novo serviço'"
        [above]="desk.openCategoryData()?.name ?? null"
        [active]="saved?.active ?? false"
      />

      <div class="flex flex-col gap-2">
        <zf-text-field
          label="Nome do serviço"
          placeholder="Ex.: Troca de torneira"
          [maxlength]="limits.nameMax"
          [value]="draft.name"
          [invalid]="desk.nameError() !== null"
          [describedBy]="desk.nameError() ? 'name-problem' : null"
          (valueChange)="desk.writeServiceName($event)"
        />
        @if (desk.nameError(); as text) {
          <zf-notice id="name-problem" kind="error">{{ text }}</zf-notice>
        }
      </div>

      <div class="border-line flex flex-col gap-3 border-t pt-5">
        <div class="flex flex-col gap-1">
          <h3 class="m-0 text-[17px] tracking-[-0.02em]">Perguntas deste serviço</h3>
          <p class="text-ink-muted m-0 text-sm leading-[1.45]">
            Só quem pede este serviço responde, nesta ordem.
          </p>
        </div>
        @for (question of draft.questions; track $index; let index = $index) {
          <div
            class="border-line flex items-center rounded-[14px] border py-3 pr-1 pl-3.5 md:gap-2 md:pr-2 md:pl-4"
          >
            <div class="flex min-w-0 flex-1 flex-col gap-[3px]">
              <span class="text-[15px] leading-[1.35] font-bold break-words">{{
                question.text
              }}</span>
              <span class="text-ink-muted text-[13px] leading-[1.4] break-words">{{
                summary(question)
              }}</span>
            </div>
            @if (index > 0) {
              <button
                type="button"
                class="flex size-11 flex-none cursor-pointer items-center justify-center rounded-xl"
                [attr.aria-label]="'Subir: ' + question.text"
                (click)="desk.raiseQuestion(index)"
              >
                <zf-icon name="chevron-up" [strokeWidth]="2" />
              </button>
            }
            <button
              type="button"
              class="flex size-11 flex-none cursor-pointer items-center justify-center rounded-xl"
              [attr.aria-label]="'Editar: ' + question.text"
              (click)="desk.editQuestion('service', index)"
            >
              <zf-icon name="pencil" />
            </button>
          </div>
        } @empty {
          <p class="bg-surface-soft m-0 rounded-[14px] p-4 text-sm leading-[1.45]">
            Nenhuma pergunta própria. O cliente responde só às perguntas para todos.
          </p>
        }
        @if (draft.questions.length < limits.questionsMax) {
          <button
            type="button"
            zfButton="outline"
            class="h-[46px] self-start px-[18px] text-[15px]"
            (click)="desk.askNewQuestion('service')"
          >
            + Adicionar pergunta
          </button>
        }
      </div>

      <div class="bg-surface-soft flex flex-col gap-2.5 rounded-[14px] p-4">
        <span id="also-asked" class="text-sm font-bold">Todo pedido também pergunta</span>
        <ul aria-labelledby="also-asked" class="m-0 flex list-none flex-wrap gap-1.5 p-0">
          @for (text of alsoAsked(); track $index) {
            <li
              class="bg-surface flex min-h-7 items-center rounded-[14px] px-3 py-1 text-[13px] font-semibold"
            >
              {{ text }}
            </li>
          }
        </ul>
        <button
          type="button"
          zfButton="link"
          class="self-start text-sm"
          (click)="desk.selectTab('questions')"
        >
          Editar as perguntas para todos
        </button>
      </div>

      @if (desk.formError(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
      <div class="flex flex-col gap-2.5 md:flex-row">
        <button
          type="submit"
          zfButton
          class="font-extrabold md:w-auto md:px-6"
          [attr.aria-busy]="desk.busy() ? 'true' : null"
        >
          Salvar serviço
        </button>
        <button
          type="button"
          zfButton="outline"
          class="h-[54px] rounded-[14px] text-base md:px-6"
          (click)="desk.close()"
        >
          Cancelar
        </button>
      </div>
    </form>
  `,
})
export class ServiceForm {
  protected readonly desk = inject(CatalogDesk);
  protected readonly limits = LIMITS;
  protected readonly summary = questionSummary;

  protected readonly alsoAsked = computed(() =>
    [FIXED_FIRST, ...this.desk.commonQuestions(), ...FIXED_LAST].map(({ text }) => text),
  );

  protected submit(event: Event): void {
    event.preventDefault();
    void this.desk.saveService();
  }
}
