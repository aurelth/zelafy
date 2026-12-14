import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** O protótipo usa três alturas de linha no texto de apoio do celular; na web é sempre a mesma (1,5). */
export type HeadingDensity = 'compact' | 'regular' | 'airy';

const BY_DENSITY: Record<HeadingDensity, { gap: string; text: string }> = {
  compact: { gap: 'gap-1.5 md:gap-2', text: 'leading-[1.4] md:leading-normal' },
  regular: { gap: 'gap-1.5 md:gap-2', text: 'leading-[1.45] md:leading-normal' },
  airy: { gap: 'gap-2', text: 'leading-normal' },
};

/** O título (h1) e o texto de apoio de um passo: 27 px no celular e 30 px na web, como no protótipo. */
@Component({
  selector: 'zf-step-heading',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'hostClass()' },
  template: `
    <h1 class="m-0 text-[27px] leading-[1.15] md:text-[30px] md:leading-[1.12]">{{ title() }}</h1>
    <p [class]="paragraphClass()"><ng-content /></p>
  `,
})
export class StepHeading {
  readonly title = input.required<string>();
  readonly density = input<HeadingDensity>('regular');

  protected readonly hostClass = computed(() => `flex flex-col ${BY_DENSITY[this.density()].gap}`);
  protected readonly paragraphClass = computed(
    () => `text-ink-muted m-0 text-[14px] md:text-[15px] ${BY_DENSITY[this.density()].text}`,
  );
}
