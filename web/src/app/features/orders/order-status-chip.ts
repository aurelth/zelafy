import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip } from '../../shared/ui/chip/chip';
import { proposalsText } from './offer-texts';
import { STATUS_TEXTS } from './order-texts';
import { OrderStatus } from './order.models';

/** A etiqueta de um pedido: azul com o número de propostas quando há o que comparar; cinza enquanto espera ou depois de encerrado. */
@Component({
  selector: 'zf-order-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'flex' },
  template: `<zf-chip [tone]="compared() ? 'info' : 'neutral'">{{ text() }}</zf-chip>`,
})
export class OrderStatusChip {
  readonly status = input.required<OrderStatus>();
  readonly proposals = input(0);
  protected readonly compared = computed(() => this.status() === 'open' && this.proposals() > 0);
  protected readonly text = computed(() =>
    this.compared() ? proposalsText(this.proposals()) : STATUS_TEXTS[this.status()],
  );
}
