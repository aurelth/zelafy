import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { toggled } from '../../util/selection';
import { Icon } from '../icon/icon';

export interface CheckOption {
  readonly value: string;
  readonly label: string;
}

/**
 * Lista de caixas de marcar dentro de um cartão com linhas separadas (o "Onde você atende?" do Atender). Cada
 * linha é uma caixa de marcar de verdade, escondida atrás do desenho: o leitor de tela anuncia "marcado" e a
 * barra de espaço funciona. A caixa marcada é cheia, com o visto; o foco do teclado usa o contorno global.
 */
@Component({
  selector: 'zf-check-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  styleUrl: './check-list.scss',
  host: {
    role: 'group',
    '[attr.aria-labelledby]': 'labelledBy()',
    '[attr.aria-describedby]': 'describedBy()',
  },
  template: `
    @for (option of options(); track option.value) {
      <label class="row" [class.checked]="isChecked(option.value)">
        <input
          class="check"
          type="checkbox"
          [checked]="isChecked(option.value)"
          (change)="toggle(option.value)"
        />
        <span class="box" aria-hidden="true">
          @if (isChecked(option.value)) {
            <zf-icon name="check" [size]="15" [strokeWidth]="3" />
          }
        </span>
        {{ option.label }}
      </label>
    }
  `,
})
export class CheckList {
  readonly options = input.required<readonly CheckOption[]>();
  /** Os códigos marcados, sempre na ordem das opções. */
  readonly value = model<readonly string[]>([]);
  /** O id do título da seção, que dá nome ao grupo. */
  readonly labelledBy = input<string | null>(null);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao grupo. */
  readonly describedBy = input<string | null>(null);

  private readonly codes = computed(() => this.options().map((option) => option.value));

  protected isChecked(code: string): boolean {
    return this.value().includes(code);
  }

  protected toggle(code: string): void {
    this.value.set(toggled(this.codes(), this.value(), code));
  }
}
