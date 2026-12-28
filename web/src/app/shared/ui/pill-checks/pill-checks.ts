import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
  model,
} from '@angular/core';
import { toggled } from '../../util/selection';
import { CheckOption } from '../check-list/check-list';
import { Icon } from '../icon/icon';

let nextId = 0;

/**
 * Caixas de marcar em forma de pílula, uma ao lado da outra (os serviços de uma categoria no Atender, desenho aprovado
 * em 2026-12-26). Cada pílula é uma caixa de marcar de verdade, escondida atrás do desenho; marcada, fica cheia e ganha
 * o visto.
 *
 * Com `single` só uma opção vale (as perguntas do pedido, desenho aprovado em 2026-12-28): cada pílula é um botão de opção, e a
 * escolhida fica só cheia, sem o visto.
 */
@Component({
  selector: 'zf-pill-checks',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: {
    '[attr.role]': "single() ? 'radiogroup' : 'group'",
    class: 'flex flex-wrap gap-2',
    '[attr.aria-labelledby]': 'labelledBy()',
    '[attr.aria-describedby]': 'describedBy()',
  },
  template: `
    @for (option of options(); track option.value) {
      <label
        class="has-focus-visible:outline-link relative flex min-h-11 cursor-pointer items-center gap-2 rounded-[22px] border-[1.5px] px-[18px] py-2 text-sm leading-tight font-bold has-focus-visible:outline-3 has-focus-visible:outline-offset-2"
        [class]="
          isChecked(option.value)
            ? 'bg-brand border-brand text-on-brand'
            : 'bg-surface border-field-line text-ink'
        "
      >
        <input
          [type]="single() ? 'radio' : 'checkbox'"
          [name]="name"
          class="absolute inset-0 m-0 size-full cursor-pointer opacity-0"
          [checked]="isChecked(option.value)"
          (change)="toggle(option.value)"
        />
        @if (!single() && isChecked(option.value)) {
          <zf-icon name="check" [size]="16" [strokeWidth]="2.6" />
        }
        {{ option.label }}
      </label>
    }
  `,
})
export class PillChecks {
  protected readonly name = `zf-pill-checks-${nextId++}`;

  readonly options = input.required<readonly CheckOption[]>();
  /** Só uma opção pode ficar marcada. */
  readonly single = input(false, { transform: booleanAttribute });
  /** Os códigos marcados, sempre na ordem das opções. */
  readonly value = model<readonly string[]>([]);
  /** O id do título que dá nome ao grupo. */
  readonly labelledBy = input<string | null>(null);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao grupo. */
  readonly describedBy = input<string | null>(null);

  private readonly codes = computed(() => this.options().map((option) => option.value));

  protected isChecked(code: string): boolean {
    return this.value().includes(code);
  }

  protected toggle(code: string): void {
    this.value.set(this.single() ? [code] : toggled(this.codes(), this.value(), code));
  }
}
