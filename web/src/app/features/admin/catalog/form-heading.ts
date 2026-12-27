import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Chip } from '../../../shared/ui/chip/chip';

/** O alto de um formulário do catálogo: o nome do que está aberto e se está ligado. */
@Component({
  selector: 'zf-form-heading',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Chip],
  host: { class: 'flex flex-wrap items-center justify-between gap-3' },
  template: `
    <div class="flex min-w-0 flex-col gap-0.5">
      @if (above(); as text) {
        <span class="text-ink-muted text-[13px] font-bold">{{ text }}</span>
      }
      <h2 class="m-0 text-2xl leading-[1.2] tracking-[-0.02em] break-words">{{ title() }}</h2>
    </div>
    @if (active()) {
      <zf-chip tone="verified" class="self-center!">Ligado</zf-chip>
    } @else {
      <zf-chip class="text-ink-muted h-[26px]! self-center! px-2.5! text-xs!">Desligado</zf-chip>
    }
  `,
})
export class FormHeading {
  readonly title = input.required<string>();
  /** A categoria de um serviço. */
  readonly above = input<string | null>(null);
  readonly active = input.required<boolean>();
}
