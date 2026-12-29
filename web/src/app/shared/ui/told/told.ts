import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type ToldTone = 'info' | 'verified' | 'danger';

const TONES: Readonly<Record<ToldTone, string>> = {
  info: 'bg-info text-on-info',
  verified: 'bg-verified text-on-verified',
  danger: 'bg-danger-soft text-danger',
};

/** O que acabou de acontecer, numa faixa no alto da página: "Pedido cancelado.", "Pagamento aprovado." */
@Component({
  selector: 'zf-told',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { role: 'status', '[class]': 'classes()' },
  template: '<ng-content />',
})
export class Told {
  readonly tone = input<ToldTone>('info');
  protected readonly classes = computed(
    () => `block rounded-xl px-3.5 py-3 text-sm leading-[1.45] font-semibold ${TONES[this.tone()]}`,
  );
}
