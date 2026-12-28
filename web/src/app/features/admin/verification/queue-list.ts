import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AdminCatalogStore } from '../catalog/admin-catalog.store';
import { ChipKind, LATE_CHIP, PersonAvatar, STATUS_CHIPS, StatusChip } from './verification-parts';
import { VerificationDesk } from './verification-desk';
import { isLate, serviceNames } from './verification-format';
import { CaseStatus, QueueItem, QueueStatus } from './verification.models';
import { timeAgo } from '../../../shared/util/time-ago';

interface Row {
  readonly id: string;
  readonly photoId: string | null;
  readonly name: string;
  readonly status: CaseStatus;
  readonly chip: ChipKind;
  readonly chipText: string;
  readonly services: string;
  /** "Enviado há 2 dias", "Aprovado ontem", "Ajuste pedido há 3 dias"; nulo se a API não mandou a data. */
  readonly when: string | null;
  readonly selected: boolean;
}

const WHEN_PREFIX: Readonly<Record<QueueStatus, string>> = {
  'in-review': 'Enviado',
  approved: 'Aprovado',
  'needs-adjustment': 'Ajuste pedido',
};

/**
 * A lista de cadastros da aba aberta (quadros aprovados em 2026-12-17): cada linha é um link que abre o
 * cadastro (`?cadastro=`), com a foto (ou as iniciais), o nome curto, as categorias, há quanto tempo e o selo do estado. Na fila,
 * quem espera há mais de 24 h ganha o selo laranja "Mais de 24 h". O cadastro aberto (no computador) tem borda de 2 px.
 */
@Component({
  selector: 'zf-queue-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, PersonAvatar, StatusChip],
  host: { class: 'flex flex-col gap-3' },
  template: `
    @for (row of rows(); track row.id) {
      <a
        [routerLink]="[]"
        [queryParams]="{ cadastro: row.id }"
        queryParamsHandling="merge"
        class="bg-surface flex items-start gap-3.5 rounded-[18px]"
        [class]="row.selected ? 'border-link border-2 p-[15px]' : 'border-line border p-4'"
        [attr.aria-current]="row.selected ? 'true' : null"
        (click)="desk.notice.set(null)"
      >
        <zf-person-avatar
          [userId]="row.id"
          [photoId]="row.photoId"
          [name]="row.name"
          [status]="row.status"
        />
        <span class="flex min-w-0 flex-1 flex-col gap-1">
          <span class="flex items-center justify-between gap-2.5">
            <span class="text-base font-bold">{{ row.name }}</span>
            <zf-status-chip [kind]="row.chip">{{ row.chipText }}</zf-status-chip>
          </span>
          <span class="text-ink-muted text-[13px]">{{ row.services }}</span>
          @if (row.when) {
            <span class="text-ink-muted text-[13px]">{{ row.when }}</span>
          }
        </span>
      </a>
    }
  `,
})
export class QueueList {
  protected readonly desk = inject(VerificationDesk);
  private readonly catalog = inject(AdminCatalogStore);

  protected readonly rows = computed<readonly Row[]>(() => {
    const tab = this.desk.tab();
    const now = this.desk.now();
    const selected = this.desk.selectedId();
    return this.desk.items().map((item) => this.rowOf(item, tab, now, selected));
  });

  private rowOf(item: QueueItem, tab: QueueStatus, now: Date, selected: string | null): Row {
    const at = tab === 'in-review' ? item.submittedAt : item.reviewedAt;
    const chip =
      tab === 'in-review' && isLate(item.submittedAt, now) ? LATE_CHIP : STATUS_CHIPS[tab];
    return {
      id: item.userId,
      photoId: item.photoId,
      name: item.shortName,
      status: tab,
      chip: chip.kind,
      chipText: chip.text,
      services: this.catalog.settled() ? serviceNames(this.catalog.catalog(), item.services) : '',
      when: at === null ? null : `${WHEN_PREFIX[tab]} ${timeAgo(at, now)}`,
      selected: item.userId === selected,
    };
  }
}
