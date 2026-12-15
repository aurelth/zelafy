import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  computed,
  input,
  model,
  output,
  signal,
  viewChild,
} from '@angular/core';

export const CODE_LENGTH = 6;

export type CodeFieldStatus = 'idle' | 'error' | 'expired';

/**
 * O campo do código de 6 dígitos: seis caixas desenhadas sobre um único `<input>` de verdade, que fica
 * transparente por cima. Assim o teclado numérico, o colar e o preenchimento automático do SMS
 * (`autocomplete="one-time-code"`) funcionam como em qualquer campo.
 */
@Component({
  selector: 'zf-code-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './code-field.scss',
  template: `
    <div class="boxes" aria-hidden="true">
      @for (box of boxes(); track box.index) {
        <div
          class="box"
          [class.error]="status() === 'error'"
          [class.expired]="status() === 'expired'"
        >
          {{ box.digit }}
          @if (box.caret) {
            <span class="caret"></span>
          }
        </div>
      }
    </div>
    <input
      #field
      class="input"
      type="text"
      inputmode="numeric"
      pattern="[0-9]*"
      [attr.maxlength]="length"
      autocomplete="one-time-code"
      aria-label="Código de 6 dígitos"
      [attr.aria-invalid]="status() === 'error' ? 'true' : null"
      [attr.aria-describedby]="describedBy()"
      [disabled]="status() === 'expired'"
      [value]="value()"
      (input)="onInput()"
      (focus)="onFocus()"
      (blur)="focused.set(false)"
    />
  `,
})
export class CodeField {
  protected readonly length = CODE_LENGTH;
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  readonly value = model('');
  readonly status = input<CodeFieldStatus>('idle');
  readonly describedBy = input<string | null>(null);
  readonly autofocus = input(false);
  /** Os 6 dígitos foram digitados (ou colados) pela pessoa. */
  readonly completed = output<string>();

  protected readonly focused = signal(false);

  protected readonly boxes = computed(() => {
    const digits = this.value().split('');
    // O cursor só aparece na caixa da vez, com o campo em foco e sem erro nem expiração. A caixa não
    // ganha borda azul: o cursor piscando basta para mostrar onde o próximo dígito entra.
    const next =
      this.focused() && this.status() === 'idle' ? Math.min(digits.length, CODE_LENGTH - 1) : -1;
    return Array.from({ length: CODE_LENGTH }, (_, index) => ({
      index,
      digit: digits[index] ?? '',
      caret: index === next && index >= digits.length,
    }));
  });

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

  protected onFocus(): void {
    this.focused.set(true);
    // Com o código errado ainda no campo, o próximo dígito digitado o substitui.
    this.field().nativeElement.select();
  }

  protected onInput(): void {
    const element = this.field().nativeElement;
    const digits = element.value.replace(/\D/g, '').slice(0, CODE_LENGTH);
    element.value = digits;
    this.value.set(digits);
    if (digits.length === CODE_LENGTH) {
      this.completed.emit(digits);
    }
  }
}
