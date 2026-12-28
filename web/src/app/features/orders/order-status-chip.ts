import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip } from '../../shared/ui/chip/chip';
import { STATUS_TEXTS } from './order-texts';
import { OrderStatus } from './order.models';

/** A etiqueta do estado de um pedido: azul enquanto espera propostas, neutra depois de encerrado. */
@Component({
  selector: 'zf-order-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'flex' },
  template: `<zf-chip [tone]="status() === 'open' ? 'info' : 'neutral'">{{ text() }}</zf-chip>`,
})
export class OrderStatusChip {
  readonly status = input.required<OrderStatus>();
  protected readonly text = computed(() => STATUS_TEXTS[this.status()]);
}
