import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { OrderGallery, ReadPhoto } from './order-gallery';
import { OrderRow } from './order-texts';

/** O que o pedido diz, uma linha para cada coisa, e as fotos dele no fim. Quem pediu e quem vai orçar veem a mesma lista. */
@Component({
  selector: 'zf-order-facts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [OrderGallery],
  host: { class: 'block' },
  template: `
    <dl class="m-0">
      @for (row of rows(); track $index) {
        <div class="border-line flex flex-col gap-0.5 border-t py-3.5 last:pb-0">
          <dt class="text-ink-muted text-[13px]">{{ row.name }}</dt>
          <dd class="m-0 text-base leading-[1.45] font-semibold break-words whitespace-pre-line">
            {{ row.text }}
          </dd>
        </div>
      }
      @if (photos() > 0) {
        <div class="border-line flex flex-col gap-2 border-t pt-3.5">
          <dt class="text-ink-muted text-[13px]">Fotos (toque para ampliar)</dt>
          <dd class="m-0"><zf-order-gallery [count]="photos()" [read]="readPhoto()" /></dd>
        </div>
      }
    </dl>
  `,
})
export class OrderFacts {
  readonly rows = input.required<readonly OrderRow[]>();
  readonly photos = input(0);
  readonly readPhoto = input<ReadPhoto>(() => Promise.reject(new Error('sem fotos')));
}
