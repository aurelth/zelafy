import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { toggled } from '../../util/selection';
import { Icon, IconName } from '../icon/icon';

export interface CardOption {
  readonly value: string;
  readonly label: string;
  readonly icon: IconName;
}

/**
 * Escolha de uma ou mais opções em cartões com ícone (o "Que serviços você faz?" do Atender): a web mostra
 * três colunas, o celular uma só. Cada cartão é uma caixa de marcar de verdade (o leitor de tela anuncia
 * "marcado" e a barra de espaço funciona), escondida atrás do desenho. Marcado, o cartão ganha a borda de 2 px
 * e a bolinha com o visto; o foco do teclado usa o contorno global.
 */
@Component({
  selector: 'zf-option-cards',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  styleUrl: './option-cards.scss',
  host: {
    role: 'group',
    '[attr.aria-labelledby]': 'labelledBy()',
    '[attr.aria-describedby]': 'describedBy()',
  },
  template: `
    @for (option of options(); track option.value) {
      <label class="card" [class.selected]="isChosen(option.value)">
        <input
          class="check"
          type="checkbox"
          [checked]="isChosen(option.value)"
          (change)="toggle(option.value)"
        />
        <zf-icon class="icon" [name]="option.icon" [size]="20" />
        <span class="name">{{ option.label }}</span>
        @if (isChosen(option.value)) {
          <span class="mark"><zf-icon name="check" [size]="14" [strokeWidth]="3" /></span>
        }
      </label>
    }
  `,
})
export class OptionCards {
  readonly options = input.required<readonly CardOption[]>();
  /** Os códigos marcados, sempre na ordem das opções. */
  readonly value = model<readonly string[]>([]);
  /** O id do título da seção, que dá nome ao grupo. */
  readonly labelledBy = input<string | null>(null);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao grupo. */
  readonly describedBy = input<string | null>(null);

  private readonly codes = computed(() => this.options().map((option) => option.value));

  protected isChosen(code: string): boolean {
    return this.value().includes(code);
  }

  protected toggle(code: string): void {
    this.value.set(toggled(this.codes(), this.value(), code));
  }
}
