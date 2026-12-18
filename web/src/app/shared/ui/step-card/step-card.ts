import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * O cartão de um passo de "Como funciona" e "Para profissionais": a ilustração do passo (o que vai dentro da
 * etiqueta `<zf-step-card>`), a bolinha com o número, o título e o texto. A ilustração é só um desenho do que o
 * app mostra, com dados de exemplo: o leitor de tela a pula.
 */
@Component({
  selector: 'zf-step-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block h-full' },
  template: `
    <div class="border-line bg-surface flex h-full flex-col gap-4 rounded-[22px] border p-5 md:p-6">
      <div
        aria-hidden="true"
        class="bg-surface-soft box-border flex min-h-28 flex-col justify-center gap-2 rounded-2xl p-3.5"
      >
        <ng-content />
      </div>
      <div class="flex items-center gap-3">
        <span
          aria-hidden="true"
          class="bg-brand text-on-brand flex size-[34px] flex-none items-center justify-center rounded-full text-[15px] font-extrabold"
        >
          {{ number() }}
        </span>
        <h3 class="m-0 text-[17px] leading-tight font-extrabold tracking-[-0.02em] md:text-lg">
          {{ title() }}
        </h3>
      </div>
      <p class="text-ink-muted m-0 text-[15px] leading-[1.55]">{{ text() }}</p>
    </div>
  `,
})
export class StepCard {
  readonly number = input.required<number>();
  readonly title = input.required<string>();
  readonly text = input.required<string>();
}
