import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';

let nextId = 0;

/**
 * Área de texto do protótipo (a "Descrição" do Atender): rótulo em cima, caixa de 120 px com a mesma borda do
 * campo de texto (1,5 px, 2 px no erro; no foco a borda não muda, só o cursor aparece) e, com `maxlength`, o
 * contador "N de M caracteres" logo abaixo, à direita. O limite vale para o navegador e a contagem usa o mesmo
 * jeito de contar dele (`length`), que é o da API.
 */
@Component({
  selector: 'zf-text-area',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './text-area.scss',
  template: `
    <label class="label" [for]="id">{{ label() }}</label>
    <div class="box" [class.invalid]="invalid()">
      <textarea
        class="input"
        [id]="id"
        [attr.placeholder]="placeholder()"
        [attr.maxlength]="maxlength()"
        [attr.aria-invalid]="invalid() ? 'true' : null"
        [attr.aria-describedby]="describedByIds()"
        [value]="value()"
        (input)="onInput($event)"
      ></textarea>
    </div>
    @if (maxlength() !== null) {
      <span class="counter" [id]="counterId"
        >{{ value().length }} de {{ maxlength() }} caracteres</span
      >
    }
  `,
})
export class TextArea {
  protected readonly id = `zf-area-${nextId++}`;
  protected readonly counterId = `${this.id}-count`;

  readonly label = input.required<string>();
  readonly value = model('');
  readonly placeholder = input<string | null>(null);
  readonly maxlength = input<number | null>(null);
  readonly invalid = input(false);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao campo (o contador também é lido). */
  readonly describedBy = input<string | null>(null);

  protected readonly describedByIds = computed(() => {
    const ids = [this.describedBy(), this.maxlength() === null ? null : this.counterId];
    return ids.filter((id) => id !== null).join(' ') || null;
  });

  protected onInput(event: Event): void {
    this.value.set((event.target as HTMLTextAreaElement).value);
  }
}
