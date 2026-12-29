import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  input,
  model,
  viewChildren,
} from '@angular/core';
import { Icon, IconName } from '../icon/icon';

export interface ChoiceOption<T extends string = string> {
  readonly value: T;
  readonly title: string;
  readonly description: string;
  /** No lugar da bolinha; a marcada ganha o visto à direita (as formas de pagamento, desenho aprovado em 2026-12-28). */
  readonly icon?: IconName;
}

let nextId = 0;

/**
 * Escolha de uma opção entre poucas, em cartões grandes (o "como você vai usar o Zelafy" do cadastro).
 * É um grupo de botões de opção: setas movem a escolha, Tab entra e sai do grupo uma vez só.
 *
 * `compact` é o "Quando?" do pedido (desenho aprovado em 2026-12-28): cartões mais baixos e a bolinha cheia no lugar do
 * visto. Com `labelledBy`, o nome do grupo é o título que já está na página.
 */
@Component({
  selector: 'zf-choice-group',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  styleUrl: './choice-group.scss',
  host: {
    role: 'radiogroup',
    '[class.compact]': 'compact()',
    '[attr.aria-labelledby]': 'labelledBy() ?? legendId',
    '[attr.aria-describedby]': 'describedBy()',
  },
  template: `
    @if (labelledBy() === null) {
      <span class="legend" [id]="legendId">{{ label() }}</span>
    }
    @for (option of options(); track option.value) {
      <button
        #card
        type="button"
        role="radio"
        class="card"
        [class.selected]="isSelected(option)"
        [attr.aria-checked]="isSelected(option)"
        [attr.tabindex]="isTabStop(option) ? 0 : -1"
        (click)="choose(option)"
        (keydown)="onKeydown($event, $index)"
      >
        @if (option.icon; as icon) {
          <zf-icon class="icon" [name]="icon" [size]="24" />
        } @else {
          <span class="dot">
            @if (isSelected(option) && !compact()) {
              <zf-icon name="check" [size]="14" [strokeWidth]="3" />
            }
          </span>
        }
        <span class="texts">
          <span class="title">{{ option.title }}</span>
          <span class="description">{{ option.description }}</span>
        </span>
        @if (option.icon && isSelected(option)) {
          <span class="dot mark"><zf-icon name="check" [size]="14" [strokeWidth]="3" /></span>
        }
      </button>
    }
  `,
})
export class ChoiceGroup {
  protected readonly legendId = `zf-choice-${nextId++}`;
  private readonly cards = viewChildren<ElementRef<HTMLButtonElement>>('card');

  readonly label = input('');
  /** O id do título da página que dá nome ao grupo, no lugar de `label`. */
  readonly labelledBy = input<string | null>(null);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao grupo. */
  readonly describedBy = input<string | null>(null);
  readonly compact = input(false, { transform: booleanAttribute });
  readonly options = input.required<readonly ChoiceOption[]>();
  readonly value = model<string | null>(null);

  protected isSelected(option: ChoiceOption): boolean {
    return option.value === this.value();
  }

  /** Só uma opção entra na ordem do Tab: a marcada, ou a primeira se nenhuma estiver marcada. */
  protected isTabStop(option: ChoiceOption): boolean {
    const selected = this.options().some((candidate) => this.isSelected(candidate));
    return selected ? this.isSelected(option) : option === this.options()[0];
  }

  protected choose(option: ChoiceOption): void {
    this.value.set(option.value);
  }

  protected onKeydown(event: KeyboardEvent, index: number): void {
    const step = ['ArrowDown', 'ArrowRight'].includes(event.key)
      ? 1
      : ['ArrowUp', 'ArrowLeft'].includes(event.key)
        ? -1
        : 0;
    if (step === 0) {
      return;
    }
    event.preventDefault();
    const options = this.options();
    const target = (index + step + options.length) % options.length;
    this.value.set(options[target].value);
    this.cards()[target].nativeElement.focus();
  }
}
