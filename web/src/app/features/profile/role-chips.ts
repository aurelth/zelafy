import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RoleCode } from '../../core/auth/auth.models';
import { ROLE_LABELS } from '../../core/auth/roles';
import { Chip, ChipTone } from '../../shared/ui/chip/chip';

/**
 * A cor de cada papel (aprovadas em 2026-12-26): amarelo da marca em "Profissional" e "Administração", que precisam
 * chamar a atenção, e azul claro em "Cliente", que quase toda conta tem.
 */
const ROLE_TONES: Readonly<Record<RoleCode, ChipTone>> = {
  client: 'info',
  professional: 'accent',
  admin: 'accent',
};

/** As etiquetas dos papéis da conta, na ordem em que a API os mandou ("Cliente", "Profissional", "Administração"). */
@Component({
  selector: 'zf-role-chips',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'block' },
  template: `
    <ul role="list" class="m-0 flex list-none flex-wrap gap-1.5 p-0">
      @for (role of roles(); track role) {
        <li class="flex">
          <zf-chip [tone]="tones[role]">{{ labels[role] }}</zf-chip>
        </li>
      }
    </ul>
  `,
})
export class RoleChips {
  readonly roles = input.required<readonly RoleCode[]>();

  protected readonly tones = ROLE_TONES;
  protected readonly labels = ROLE_LABELS;
}
