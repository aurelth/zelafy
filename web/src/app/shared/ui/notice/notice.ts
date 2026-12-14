import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon, IconName } from '../icon/icon';

/**
 * Aviso curto dentro do formulário.
 * - error: texto vermelho com o alerta, anunciado na hora (role="alert");
 * - info: faixa amarela com o visto, anunciada com calma (role="status").
 */
@Component({
  selector: 'zf-notice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: {
    '[attr.role]': "kind() === 'error' ? 'alert' : 'status'",
    '[class]': 'classes()',
  },
  template: `
    <zf-icon [name]="icon()" class="mt-px" />
    <span><ng-content /></span>
  `,
})
export class Notice {
  readonly kind = input<'error' | 'info'>('info');

  protected readonly icon = computed<IconName>(() =>
    this.kind() === 'error' ? 'alert' : 'check-circle',
  );

  protected readonly classes = computed(() =>
    this.kind() === 'error'
      ? 'flex items-start gap-2 text-[14px] leading-[1.4] font-semibold text-danger'
      : 'flex items-start gap-2.5 rounded-[14px] bg-accent-soft px-3.5 py-3 text-[14px] leading-[1.4] font-semibold text-on-accent',
  );
}
