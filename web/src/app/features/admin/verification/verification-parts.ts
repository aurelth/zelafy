import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Avatar, OwnAvatar } from '../../../shared/ui/avatar/avatar';
import { PeoplePhotos } from './people-photos';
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

/** O círculo de quem enviou o cadastro: a foto de perfil ou as iniciais, na cor do estado. */
@Component({
  selector: 'zf-person-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar],
  host: { class: 'flex-none', '[style.width.px]': 'size()', '[style.height.px]': 'size()' },
  template: `<zf-avatar [class]="classes()" [name]="name()" [photo]="url()" />`,
})
export class PersonAvatar {
  readonly userId = input.required<string>();
  readonly photoId = input.required<string | null>();
  readonly name = input.required<string>();
  readonly status = input.required<CaseStatus>();
  readonly size = input(48);

  private readonly photos = inject(PeoplePhotos);

  protected readonly url = computed(() => {
    const photoId = this.photoId();
    return photoId === null ? null : (this.photos.urls()[photoId] ?? null);
  });
  protected readonly classes = computed(
    () => `size-full text-base ${AVATAR_COLORS[this.status()]}`,
  );

  constructor() {
    effect(() => {
      const photoId = this.photoId();
      if (photoId !== null) {
        void this.photos.load(this.userId(), photoId);
      }
    });
  }
}

/**
 * O selo "Administração" e o círculo de quem está no painel (a própria foto ou as iniciais; "AD" se a conta não tem
 * nome). O círculo leva ao Perfil, de onde se sai da conta.
 */
@Component({
  selector: 'zf-admin-who',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [OwnAvatar, RouterLink],
  host: { class: 'flex items-center' },
  template: `
    <span
      class="bg-accent text-on-accent flex items-center rounded-2xl font-bold whitespace-nowrap"
      [class]="compact() ? 'h-[30px] px-2.5 text-xs' : 'h-8 px-3 text-[13px]'"
      >Administração</span
    >
    <a
      routerLink="/perfil"
      aria-label="Meu perfil"
      class="flex-none rounded-full"
      [class]="compact() ? 'ml-2 size-10 text-sm' : 'ml-3 size-12 text-base'"
      ><zf-own-avatar class="size-full" fallback="AD"
    /></a>
  `,
})
export class AdminWho {
  /** O tamanho da barra do celular (selo e círculo menores). */
  readonly compact = input(false);
}
