import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Params, RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';

/** O alto de uma página de pedido: o voltar, o título, a etiqueta de estado (se houver) e uma linha embaixo. */
@Component({
  selector: 'zf-page-top',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
  host: { class: 'flex flex-col gap-3.5 md:gap-5' },
  template: `
    <a
      [routerLink]="back()"
      [queryParams]="params()"
      class="text-ink-muted hover:text-ink hidden min-h-11 items-center gap-1.5 self-start text-sm font-bold md:inline-flex"
    >
      <zf-icon name="chevron-left" [size]="18" />
      {{ label() }}
    </a>
    <div class="flex flex-col gap-3.5 md:gap-2">
      <div class="flex min-h-[46px] items-center gap-3 md:order-2 md:min-h-0">
        <a
          zfButton="square"
          [routerLink]="back()"
          [queryParams]="params()"
          [attr.aria-label]="'Voltar para ' + label()"
          class="md:hidden"
        >
          <zf-icon name="chevron-left" />
        </a>
        <h1 class="m-0 min-w-0 text-[22px] leading-[1.15] break-words md:text-[32px]">
          {{ title() }}
        </h1>
      </div>
      <ng-content />
      @if (text(); as line) {
        <span class="text-ink-muted text-sm md:order-3">{{ line }}</span>
      }
    </div>
  `,
})
export class PageTop {
  readonly back = input.required<string>();
  readonly params = input<Params>({});
  /** Para onde o voltar leva ("Meus pedidos"). */
  readonly label = input.required<string>();
  readonly title = input.required<string>();
  readonly text = input<string | null>(null);
}
