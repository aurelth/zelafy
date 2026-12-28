import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
  model,
} from '@angular/core';
import { toggled } from '../../util/selection';
import { Icon, IconName } from '../icon/icon';

export interface CardOption {
  readonly value: string;
  readonly label: string;
  readonly icon?: IconName;
}

let nextId = 0;

/**
 * Escolha de uma ou mais opções em cartões com ícone (o "Que serviços você faz?" do Atender): a web mostra
 * três colunas, o celular uma só. Cada cartão é uma caixa de marcar de verdade (o leitor de tela anuncia
 * "marcado" e a barra de espaço funciona), escondida atrás do desenho. Marcado, o cartão ganha a borda de 2 px
 * e a bolinha com o visto; o foco do teclado usa o contorno global.
 *
 * Com `single` só uma opção vale (o "O que precisa ser feito?" da Home, desenho aprovado em 2026-12-26): os cartões
 * ficam um embaixo do outro em qualquer tamanho, e cada um é um botão de opção de verdade. `columns` devolve a eles as três
 * colunas da web (as listas do pedido, desenho aprovado em 2026-12-28).
 */
@Component({
  selector: 'zf-option-cards',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  styleUrl: './option-cards.scss',
  host: {
    '[attr.role]': "single() ? 'radiogroup' : 'group'",
    '[class.stacked]': 'single() && !columns()',
    '[attr.aria-labelledby]': 'labelledBy()',
    '[attr.aria-describedby]': 'describedBy()',
  },
  template: `
    @for (option of options(); track option.value) {
      <label class="card" [class.selected]="isChosen(option.value)">
        <input
          class="check"
          [type]="single() ? 'radio' : 'checkbox'"
          [name]="name"
          [checked]="isChosen(option.value)"
          (change)="toggle(option.value)"
        />
        @if (option.icon; as icon) {
          <zf-icon class="icon" [name]="icon" [size]="20" />
        }
        <span class="name">{{ option.label }}</span>
        @if (isChosen(option.value)) {
          <span class="mark"><zf-icon name="check" [size]="14" [strokeWidth]="3" /></span>
        }
      </label>
    }
  `,
})
export class OptionCards {
  protected readonly name = `zf-option-cards-${nextId++}`;

  readonly options = input.required<readonly CardOption[]>();
  /** Só uma opção pode ficar marcada. */
  readonly single = input(false, { transform: booleanAttribute });
  /** Com `single`: três colunas na web, em vez de um cartão embaixo do outro. */
  readonly columns = input(false, { transform: booleanAttribute });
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
    this.value.set(this.single() ? [code] : toggled(this.codes(), this.value(), code));
  }
}
