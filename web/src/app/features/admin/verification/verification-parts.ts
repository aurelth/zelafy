import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { initials } from '../../../shared/util/person';
import { CaseStatus, QueueStatus } from './verification.models';

export type ChipKind = 'wait' | 'late' | 'ok' | 'adjust';

/** O selo de cada estado do cadastro, com o texto dos quadros aprovados. */
export const STATUS_CHIPS: Readonly<
  Record<QueueStatus, { readonly kind: ChipKind; readonly text: string }>
> = {
  'in-review': { kind: 'wait', text: 'Aguardando' },
  approved: { kind: 'ok', text: 'Verificado' },
  'needs-adjustment': { kind: 'adjust', text: 'Precisa de ajuste' },
};

/** O selo de quem espera há mais de 24 h na fila. */
export const LATE_CHIP = { kind: 'late', text: 'Mais de 24 h' } as const;

const CHIP_COLORS: Readonly<Record<ChipKind, string>> = {
  wait: 'bg-accent-soft text-on-accent',
  late: 'bg-attention-soft text-late border-attention border',
  ok: 'bg-verified text-on-verified',
  adjust: 'bg-danger-soft text-danger',
};

/**
 * O selo de estado dos quadros aprovados: "Aguardando" (amarelo), "Mais de 24 h" (laranja, com contorno),
 * "Verificado" e "Precisa de ajuste". O texto é o conteúdo; a cor sozinha nunca diz o estado.
 */
@Component({
  selector: 'zf-status-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
  template: '<ng-content />',
})
export class StatusChip {
  readonly kind = input.required<ChipKind>();

  protected readonly classes = computed(
    () =>
      `inline-flex h-[26px] flex-none items-center gap-1.5 rounded-[13px] px-2.5 text-xs font-bold whitespace-nowrap ${CHIP_COLORS[this.kind()]}`,
  );
}

const AVATAR_COLORS: Readonly<Record<CaseStatus, string>> = {
  incomplete: 'bg-surface-soft text-ink',
  'in-review': 'bg-accent-soft text-on-accent',
  approved: 'bg-verified text-on-verified',
  'needs-adjustment': 'bg-surface-soft text-ink',
};

/** O círculo com as iniciais de quem enviou o cadastro (o nome vem escrito ao lado, por isso fica escondido do leitor de tela). */
@Component({
  selector: 'zf-person-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    'aria-hidden': 'true',
    '[class]': 'classes()',
    '[style.width.px]': 'size()',
    '[style.height.px]': 'size()',
  },
  template: '{{ letters() }}',
})
export class PersonAvatar {
  readonly name = input.required<string>();
  readonly status = input.required<CaseStatus>();
  readonly size = input(48);

  protected readonly letters = computed(() => initials(this.name()));

  protected readonly classes = computed(
    () =>
      `flex flex-none items-center justify-center rounded-full text-base font-bold ${AVATAR_COLORS[this.status()]}`,
  );
}

/**
 * O selo "Administração" e o círculo de quem está no painel (as iniciais do próprio nome; "AD" se a conta não tem
 * nome). O círculo leva ao Perfil, de onde se sai da conta.
 */
@Component({
  selector: 'zf-admin-who',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  host: { class: 'flex items-center' },
  template: `
    <span
      class="bg-verified text-on-verified flex items-center rounded-2xl font-bold whitespace-nowrap"
      [class]="compact() ? 'h-[30px] px-2.5 text-xs' : 'h-8 px-3 text-[13px]'"
      >Administração</span
    >
    <a
      routerLink="/perfil"
      aria-label="Meu perfil"
      class="bg-surface-soft text-ink flex flex-none items-center justify-center rounded-full font-bold"
      [class]="compact() ? 'ml-2 size-10 text-sm' : 'ml-3 size-12 text-base'"
      >{{ letters() }}</a
    >
  `,
})
export class AdminWho {
  /** As iniciais de quem entrou; vazio vira "AD". */
  readonly initials = input('');
  /** O tamanho da barra do celular (selo e círculo menores). */
  readonly compact = input(false);

  protected readonly letters = computed(() => this.initials() || 'AD');
}
