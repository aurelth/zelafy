import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/**
 * A chave de ligar e desligar do painel (desenho aprovado em 2026-12-26). Não guarda nada: mostra o que está valendo e
 * avisa que a pessoa pediu para trocar (`flipped`), porque quem decide é o servidor e às vezes é preciso confirmar antes.
 */
@Component({
  selector: 'zf-switch',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-none' },
  template: `
    <button
      type="button"
      role="switch"
      class="flex h-11 w-12 cursor-pointer items-center rounded-xl"
      [attr.aria-checked]="checked()"
      [attr.aria-label]="label()"
      (click)="flipped.emit(!checked())"
    >
      <span
        class="flex h-7 w-12 items-center rounded-[14px] border-2 px-[3px]"
        [class]="
          checked()
            ? 'bg-brand border-brand justify-end'
            : 'bg-surface border-field-line justify-start'
        "
      >
        <span
          class="size-[18px] rounded-full"
          [class]="checked() ? 'bg-on-brand' : 'bg-field-line'"
        ></span>
      </span>
    </button>
  `,
})
export class Switch {
  readonly checked = input.required<boolean>();
  /** O que a chave liga ("Mostrar Pintura para os clientes"). */
  readonly label = input.required<string>();
  /** O estado que a pessoa pediu. */
  readonly flipped = output<boolean>();
}
