import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  inject,
  input,
} from '@angular/core';
import { CatalogQuestion } from '../../core/catalog/catalog.models';
import { Notice } from '../../shared/ui/notice/notice';
import { PillChecks } from '../../shared/ui/pill-checks/pill-checks';
import { OrderDraft } from './order-draft';
import { ORDER_LIMITS } from './order.models';

/** Uma pergunta do pedido, do jeito que o Admin a fez: pílulas (uma ou várias), um número ou um texto curto. */
@Component({
  selector: 'zf-question-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Notice, PillChecks],
  host: { class: 'flex flex-col gap-2.5' },
  template: `
    @let asked = question();
    @let wrong = draft.questionProblem(asked);
    <div class="flex flex-col gap-0.5">
      @if (big()) {
        <h2 [id]="titleId()" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
          {{ asked.text }}
        </h2>
      } @else {
        <h3
          [id]="titleId()"
          class="m-0 text-[15px] leading-[1.4] font-bold tracking-normal break-words"
        >
          {{ asked.text }}
        </h3>
      }
      @if (hint(); as text) {
        <span class="text-ink-muted text-[13px] leading-[1.4]">{{ text }}</span>
      }
    </div>
    @if (listed()) {
      <zf-pill-checks
        [single]="asked.kind === 'one'"
        [labelledBy]="titleId()"
        [describedBy]="wrong ? problemId() : null"
        [options]="options()"
        [value]="draft.answerOf(asked)"
        (valueChange)="draft.answer(asked, $event)"
      />
    } @else {
      <input
        type="text"
        class="bg-surface text-ink box-border h-[54px] rounded-[14px] border-[1.5px] px-4 text-[17px] font-semibold"
        [class]="
          (wrong ? 'border-danger ' : 'border-field-line ') + (numeric() ? 'w-[140px]' : 'w-full')
        "
        [attr.inputmode]="numeric() ? 'numeric' : null"
        [attr.maxlength]="numeric() ? limits.numberDigits : limits.textMax"
        [attr.aria-labelledby]="titleId()"
        [attr.aria-invalid]="wrong ? 'true' : null"
        [attr.aria-describedby]="wrong ? problemId() : null"
        [value]="draft.answerOf(asked)[0] ?? ''"
        (input)="write($event)"
      />
    }
    @if (wrong) {
      <zf-notice [id]="problemId()" kind="error">{{ wrong }}</zf-notice>
    }
  `,
})
export class QuestionField {
  protected readonly draft = inject(OrderDraft);
  protected readonly limits = ORDER_LIMITS;

  readonly question = input.required<CatalogQuestion>();
  /** A pergunta é uma seção da página (a de todos os serviços), e não uma linha do cartão. */
  readonly big = input(false, { transform: booleanAttribute });

  protected readonly titleId = computed(() => `question-${this.question().id}`);
  protected readonly problemId = computed(() => `${this.titleId()}-problem`);
  protected readonly numeric = computed(() => this.question().kind === 'number');
  protected readonly listed = computed(() => this.question().options.length > 0);
  protected readonly options = computed(() =>
    this.question().options.map((option) => ({ value: option, label: option })),
  );
  protected readonly hint = computed(() => {
    const { kind, required } = this.question();
    const texts = [
      kind === 'many' ? 'Marque quantas quiser.' : '',
      required ? '' : 'Opcional.',
    ].filter(Boolean);
    return texts.join(' ');
  });

  protected write(event: Event): void {
    const field = event.target as HTMLInputElement;
    const text = this.numeric() ? field.value.replace(/\D/g, '').replace(/^0+/, '') : field.value;
    // Escreve de volta: uma letra recusada não muda a resposta, e o Angular não repintaria o campo.
    field.value = text;
    this.draft.answer(this.question(), text.trim() ? [text] : []);
  }
}
