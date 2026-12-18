import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * O cartão de um motivo de "O que muda para você" ("Como funciona" e "Para profissionais"): a barrinha
 * amarela, o título e o texto. `level` é o nível do título na página (3 ou 4), para a ordem dos títulos
 * não pular um nível.
 */
@Component({
  selector: 'zf-benefit-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block h-full' },
  template: `
    <div class="border-line bg-surface flex h-full flex-col gap-2 rounded-[18px] border p-[22px]">
      <span aria-hidden="true" class="bg-accent mb-1 block h-[3px] w-8 rounded-sm"></span>
      @if (level() === 3) {
        <h3 class="m-0 text-[17px] leading-[1.25] font-extrabold tracking-[-0.02em]">
          {{ title() }}
        </h3>
      } @else {
        <h4 class="m-0 text-[17px] leading-[1.25] font-extrabold tracking-[-0.02em]">
          {{ title() }}
        </h4>
      }
      <p class="text-ink-muted m-0 text-[15px] leading-[1.5]">{{ text() }}</p>
    </div>
  `,
})
export class BenefitCard {
  readonly title = input.required<string>();
  readonly text = input.required<string>();
  readonly level = input<3 | 4>(4);
}
