import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip, StatusLook } from '../../shared/ui/chip/chip';
import { proposalsText } from './offer-texts';
import { OrderStatus } from './order.models';

const LOOKS: Readonly<Record<OrderStatus, StatusLook>> = {
  open: { tone: 'waiting', icon: 'clock', text: 'Aguardando propostas' },
  paying: { tone: 'info', icon: 'pay', text: 'Falta pagar' },
  hired: { tone: 'verified', icon: 'lock', text: 'Contratado' },
  cancelled: { tone: 'danger', icon: 'x', text: 'Cancelado' },
};

/** A etiqueta de um pedido, como o cliente a vê (cores aprovadas em 2026-12-28). Com propostas para comparar, diz quantas. */
@Component({
  selector: 'zf-order-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'flex' },
  template: `<zf-chip [tone]="look().tone" [icon]="look().icon">{{ look().text }}</zf-chip>`,
})
export class OrderStatusChip {
  readonly status = input.required<OrderStatus>();
  readonly proposals = input(0);
  protected readonly look = computed<StatusLook>(() =>
    this.status() === 'open' && this.proposals() > 0
      ? { tone: 'info', icon: 'messages', text: proposalsText(this.proposals()) }
      : LOOKS[this.status()],
  );
}
