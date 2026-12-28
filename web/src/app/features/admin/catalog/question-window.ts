import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { Overlay } from '../../../shared/ui/overlay/overlay';
import { Switch } from '../../../shared/ui/switch/switch';
import { TextField } from '../../../shared/ui/text-field/text-field';
import { QuestionKind } from '../../../core/catalog/catalog.models';
import { LIMITS, QUESTION_KINDS, QuestionDraft, hasOptions } from './admin-catalog.models';
import { CatalogDesk, NEW_QUESTION } from './catalog-desk';

/**
 * A janela de escrever uma pergunta (desenho aprovado em 2026-12-26): o texto, o tipo de resposta, as opções (só nas de
 * escolha) e se a resposta é obrigatória. Só passa adiante uma pergunta que a API aceita.
 */
@Component({
  selector: 'zf-question-window',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, Overlay, Switch, TextField],
  host: { class: 'contents' },
  template: `
    @let draft = this.draft();
    <zf-overlay labelledBy="question-title" (dismissed)="close()">
      <form class="flex flex-col gap-3.5 md:gap-[18px]" novalidate (submit)="submit($event)">
        <div class="flex flex-col gap-0.5">
          <h2 id="question-title" class="m-0 text-[22px] leading-[1.2] tracking-[-0.02em]">
            {{ isNew ? 'Nova pergunta' : 'Editar pergunta' }}
          </h2>
          <span class="text-ink-muted text-sm break-words">{{ where() }}</span>
        </div>

        <div class="flex flex-col gap-2">
          <zf-text-field
            label="Pergunta"
            placeholder="Ex.: Quantos aparelhos?"
            [autofocus]="isNew"
            [maxlength]="limits.questionMax"
            [value]="draft.text"
            [invalid]="textError() !== null"
            [describedBy]="textError() ? 'question-problem' : null"
            (valueChange)="write({ text: $event })"
          />
          @if (textError(); as text) {
            <zf-notice id="question-problem" kind="error">{{ text }}</zf-notice>
          }
        </div>

        <fieldset class="m-0 min-w-0 border-0 p-0">
          <legend class="text-ink-muted mb-2 p-0 text-xs font-bold">Tipo de resposta</legend>
          <div class="grid grid-cols-2 gap-2">
            @for (option of kinds; track option.kind) {
              <label
                class="border-line has-checked:border-link has-checked:bg-surface-soft has-focus-visible:outline-link relative flex min-h-14 cursor-pointer flex-col justify-center gap-0.5 rounded-[14px] border-2 px-3.5 py-2 has-focus-visible:outline-3 has-focus-visible:outline-offset-2"
              >
                <input
                  type="radio"
                  name="question-kind"
                  class="absolute inset-0 m-0 size-full cursor-pointer opacity-0"
                  [checked]="draft.kind === option.kind"
                  (change)="chooseKind(option.kind)"
                />
                <span class="text-sm font-bold">{{ option.name }}</span>
                <span class="text-ink-muted text-xs">{{ option.hint }}</span>
              </label>
            }
          </div>
        </fieldset>

        @if (withOptions()) {
          <div role="group" aria-labelledby="options-label" class="flex flex-col gap-2">
            <span id="options-label" class="text-ink-muted text-xs font-bold">Opções</span>
            @for (option of draft.options; track $index; let index = $index) {
              <div class="flex gap-2">
                <input
                  type="text"
                  class="border-field-line bg-surface text-ink placeholder:text-ink-muted h-11 min-w-0 flex-1 rounded-xl border-[1.5px] px-3.5 text-[15px] font-semibold md:h-[46px]"
                  placeholder="Escreva a opção"
                  [attr.aria-label]="'Opção ' + (index + 1)"
                  [attr.maxlength]="limits.optionMax"
                  [value]="option"
                  (input)="writeOption(index, $event)"
                />
                @if (draft.options.length > limits.optionsMin) {
                  <button
                    type="button"
                    zfButton="square"
                    [attr.aria-label]="'Remover a opção ' + (index + 1)"
                    (click)="removeOption(index)"
                  >
                    <zf-icon name="x" [size]="18" [strokeWidth]="2" />
                  </button>
                }
              </div>
            }
            @if (optionsError(); as text) {
              <zf-notice kind="error">{{ text }}</zf-notice>
            }
            @if (draft.options.length < limits.optionsMax) {
              <button
                type="button"
                zfButton="link"
                class="self-start text-sm"
                (click)="write({ options: [...draft.options, ''] })"
              >
                + Adicionar opção
              </button>
            }
          </div>
        }

        <div class="flex items-center justify-between gap-3">
          <span class="text-[15px] font-bold" aria-hidden="true">Resposta obrigatória</span>
          <zf-switch
            label="Resposta obrigatória"
            [checked]="draft.required"
            (flipped)="write({ required: $event })"
          />
        </div>

        @if (desk.questionError(); as text) {
          <zf-notice kind="error">{{ text }}</zf-notice>
        }
        <div class="flex gap-2.5">
          <button
            type="button"
            zfButton="outline"
            class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
            (click)="close()"
          >
            Cancelar
          </button>
          <button
            type="submit"
            zfButton
            class="min-w-0 flex-1 px-0 font-extrabold"
            [attr.aria-busy]="desk.busy() ? 'true' : null"
          >
            Salvar pergunta
          </button>
        </div>
        @if (!isNew) {
          <button
            type="button"
            zfButton="link"
            class="text-danger justify-center text-[15px]"
            (click)="desk.removeQuestion()"
          >
            Remover pergunta
          </button>
        }
      </form>
    </zf-overlay>
  `,
})
export class QuestionWindow {
  protected readonly desk = inject(CatalogDesk);
  private readonly opened = this.desk.question();

  protected readonly kinds = QUESTION_KINDS;
  protected readonly limits = LIMITS;
  protected readonly isNew = this.opened?.index === null;
  protected readonly draft = signal<QuestionDraft>(this.opened?.draft ?? NEW_QUESTION);
  protected readonly withOptions = computed(() => hasOptions(this.draft().kind));
  protected readonly textError = signal<string | null>(null);
  protected readonly optionsError = signal<string | null>(null);

  protected readonly where = computed(() => {
    if (this.opened?.list === 'common') {
      return 'Para todos os serviços';
    }
    const service = this.desk.serviceDraft().name.trim() || 'Novo serviço';
    return `${this.desk.openCategoryData()?.name ?? ''} · ${service}`;
  });

  protected write(change: Partial<QuestionDraft>): void {
    this.draft.update((draft) => ({ ...draft, ...change }));
    this.textError.set(null);
    this.optionsError.set(null);
  }

  /** Trocar o tipo não apaga as opções: quem voltar a uma pergunta de escolha as encontra. */
  protected chooseKind(kind: QuestionKind): void {
    this.write({ kind });
  }

  protected writeOption(index: number, event: Event): void {
    const { value } = event.target as HTMLInputElement;
    this.write({ options: this.draft().options.map((old, i) => (i === index ? value : old)) });
  }

  protected removeOption(index: number): void {
    this.write({ options: this.draft().options.filter((_, i) => i !== index) });
  }

  protected close(): void {
    this.desk.question.set(null);
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.desk.busy()) {
      return;
    }
    const draft = this.draft();
    const text = draft.text.trim();
    // Uma linha de opção deixada em branco não é erro: só não vai.
    const options = this.withOptions()
      ? draft.options.map((option) => option.trim()).filter((option) => option !== '')
      : [];
    this.textError.set(
      text.length < LIMITS.questionMin || !/[\p{L}\p{N}]/u.test(text)
        ? 'Escreva a pergunta.'
        : null,
    );
    this.optionsError.set(this.withOptions() ? optionsProblem(options) : null);
    if (this.textError() === null && this.optionsError() === null) {
      void this.desk.putQuestion({ ...draft, text, options });
    }
  }
}

function optionsProblem(options: readonly string[]): string | null {
  if (options.length < LIMITS.optionsMin) {
    return 'Escreva pelo menos duas opções.';
  }
  const different = new Set(options.map((option) => option.toLocaleUpperCase('pt-BR')));
  return different.size < options.length ? 'Há duas opções iguais.' : null;
}
