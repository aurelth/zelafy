import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { formatMoney } from '../../shared/util/money';

export interface AmountRow {
  readonly name: string;
  readonly value: string;
}

/** "Taxa do Zelafy" e "Você recebe". O valor já inclui a taxa: o cliente não paga nada a mais. */
export const netRows = (amountCents: number, fee: number): readonly AmountRow[] => [
  { name: 'Taxa do Zelafy', value: `− ${formatMoney(fee)}` },
  { name: 'Você recebe', value: formatMoney(amountCents - fee) },
];

/** Uma conta de valores, uma linha para cada um e o total na última. */
@Component({
  selector: 'zf-net-amount',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <dl class="m-0 flex flex-col gap-2">
      @for (row of rows(); track row.name; let last = $last) {
        <div
          class="flex justify-between gap-3"
          [class]="last ? 'border-line border-t pt-3 text-lg font-extrabold' : 'text-[15px]'"
        >
          <dt>{{ row.name }}</dt>
          <dd class="m-0 whitespace-nowrap">{{ row.value }}</dd>
        </div>
      }
    </dl>
  `,
})
export class NetAmount {
  readonly rows = input.required<readonly AmountRow[]>();
}
