import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  input,
  model,
  signal,
  viewChild,
} from '@angular/core';

let nextId = 0;

/**
 * Campo de texto do protótipo: rótulo em cima, caixa de 56 px, borda de 1,5 px (2 px no foco e no erro) e,
 * se quiser, um prefixo fixo (o "+55" do celular). Quem usa pode passar um `formatter` (a máscara).
 */
@Component({
  selector: 'zf-text-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './text-field.scss',
  template: `
    <label class="label" [for]="id">{{ label() }}</label>
    <div class="box" [class.focus]="focused()" [class.invalid]="invalid()">
      @if (prefix(); as fixed) {
        <span class="prefix">{{ fixed }}</span>
      }
      <input
        #field
        class="input"
        [class.input-after-prefix]="prefix() !== ''"
        [id]="id"
        [type]="type()"
        [attr.inputmode]="inputmode()"
        [attr.autocomplete]="autocomplete()"
        [attr.placeholder]="placeholder()"
        [attr.maxlength]="maxlength()"
        [attr.aria-invalid]="invalid() ? 'true' : null"
        [attr.aria-describedby]="describedBy()"
        [value]="value()"
        (input)="onInput()"
        (focus)="focused.set(true)"
        (blur)="focused.set(false)"
      />
    </div>
  `,
})
export class TextField {
  protected readonly id = `zf-field-${nextId++}`;
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  readonly label = input.required<string>();
  readonly value = model('');
  readonly prefix = input('');
  readonly type = input<'text' | 'tel'>('text');
  readonly inputmode = input<string | null>(null);
  readonly autocomplete = input<string | null>(null);
  readonly placeholder = input<string | null>(null);
  readonly maxlength = input<number | null>(null);
  readonly invalid = input(false);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao campo. */
  readonly describedBy = input<string | null>(null);
  /** A máscara: recebe o que a pessoa digitou e devolve o que fica no campo. */
  readonly formatter = input<(value: string) => string>((value) => value);
  readonly autofocus = input(false);

  protected readonly focused = signal(false);

  constructor() {
    afterNextRender(() => {
      if (this.autofocus()) {
        this.focus();
      }
    });
  }

  focus(): void {
    this.field().nativeElement.focus();
  }

  protected onInput(): void {
    const element = this.field().nativeElement;
    const formatted = this.formatter()(element.value);
    // Escreve de volta: se a máscara recusou o que foi digitado (uma letra), o valor do modelo não
    // muda e o Angular não repintaria o campo sozinho.
    element.value = formatted;
    this.value.set(formatted);
  }
}
