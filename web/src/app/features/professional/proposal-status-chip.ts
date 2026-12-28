import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip, ChipTone } from '../../shared/ui/chip/chip';
import { ProposalStatus } from './open-order.models';

const STATUSES: Readonly<
  Record<ProposalStatus, { readonly tone: ChipTone; readonly text: string }>
> = {
  sent: { tone: 'info', text: 'Enviada' },
  expired: { tone: 'attention', text: 'A data passou' },
  'order-cancelled': { tone: 'neutral', text: 'Pedido cancelado' },
};

/** A etiqueta de uma proposta enviada. */
@Component({
  selector: 'zf-proposal-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'flex' },
  template: `<zf-chip [tone]="view().tone">{{ view().text }}</zf-chip>`,
})
export class ProposalStatusChip {
  readonly status = input.required<ProposalStatus>();
  protected readonly view = computed(() => STATUSES[this.status()]);
}
