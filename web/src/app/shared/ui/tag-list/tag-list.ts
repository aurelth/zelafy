import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon, IconName } from '../icon/icon';

export interface Tag {
  readonly text: string;
  readonly icon: IconName;
}

/** Etiquetas com ícone, uma ao lado da outra: os serviços e as cidades de um profissional. */
@Component({
  selector: 'zf-tag-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  template: `
    <ul class="m-0 flex list-none flex-wrap gap-2 p-0">
      @for (tag of tags(); track tag.text) {
        <li
          class="bg-surface-soft text-ink flex min-h-9 items-center gap-2 rounded-xl px-3 py-1.5 text-sm leading-[1.35] font-bold"
        >
          <zf-icon [name]="tag.icon" [size]="18" class="text-link" />
          {{ tag.text }}
        </li>
      }
    </ul>
  `,
})
export class TagList {
  readonly tags = input.required<readonly Tag[]>();
}
