import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon, IconName } from '../../shared/ui/icon/icon';

/** Um cartão que explica o que falta ou o que aconteceu, com um botão embaixo se houver o que fazer (`action`). */
@Component({
  selector: 'zf-info-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: { class: 'border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-5' },
  template: `
    <div class="flex items-start gap-3.5">
      <span
        class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-full"
      >
        <zf-icon [name]="icon()" [size]="22" />
      </span>
      <div class="flex min-w-0 flex-col gap-1">
        <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">{{ title() }}</h2>
        <p class="text-ink-muted m-0 text-sm leading-normal"><ng-content /></p>
      </div>
    </div>
    <ng-content select="[action]" />
  `,
})
export class InfoCard {
  readonly icon = input.required<IconName>();
  readonly title = input.required<string>();
}
