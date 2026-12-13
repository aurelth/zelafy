import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Logo } from '../../shared/ui/logo/logo';

/**
 * Página provisória da raiz: existe só para o esqueleto ter o que mostrar.
 * Sai quando a home do protótipo for implementada (depois de aprovada, regra 9).
 */
@Component({
  selector: 'zf-placeholder-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Logo],
  host: { class: 'block' },
  template: `
    <main class="grid min-h-dvh place-items-center p-6" style="--zf-logo-ring: var(--zf-page)">
      <div class="flex flex-col items-center gap-3 text-center">
        <zf-logo />
        <p class="text-ink-muted text-sm font-semibold">Em construção</p>
      </div>
    </main>
  `,
})
export class PlaceholderPage {}
