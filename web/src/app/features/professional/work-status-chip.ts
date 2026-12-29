import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip, StatusLook } from '../../shared/ui/chip/chip';
import { JobStatus } from './job.models';
import { ProposalStatus } from './open-order.models';

/** Tudo o que um trabalho pode ser no painel: um pedido novo, uma proposta enviada ou um serviço contratado. */
export type WorkStatus = 'new' | ProposalStatus | JobStatus;

const CANCELLED: StatusLook = { tone: 'danger', icon: 'x', text: 'Cancelado' };
const LOOKS: Readonly<Record<WorkStatus, StatusLook>> = {
  new: { tone: 'info', icon: 'bell', text: 'Novo' },
  sent: { tone: 'waiting', icon: 'clock', text: 'Aguardando o cliente' },
  expired: { tone: 'neutral', icon: 'minus', text: 'A data passou' },
  'not-chosen': { tone: 'neutral', icon: 'minus', text: 'Não escolhida' },
  'order-cancelled': CANCELLED,
  hired: { tone: 'verified', icon: 'lock', text: 'Contratado' },
  cancelled: CANCELLED,
};

/** A etiqueta de um pedido, uma proposta ou um serviço, como o profissional a vê (cores aprovadas em 2026-12-28). */
@Component({
  selector: 'zf-work-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'flex' },
  template: `<zf-chip [tone]="look().tone" [icon]="look().icon">{{ look().text }}</zf-chip>`,
})
export class WorkStatusChip {
  readonly status = input.required<WorkStatus>();
  protected readonly look = computed(() => LOOKS[this.status()]);
}
