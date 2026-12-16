import { ChangeDetectionStrategy, Component } from '@angular/core';

/** O rodapé da web (a partir de 768 px): só o nome do Zelafy. */
@Component({
  selector: 'zf-site-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'hidden md:block' },
  template: `
    <footer class="border-line bg-surface border-t">
      <div class="mx-auto flex max-w-[1228px] px-6 py-7">
        <span class="text-ink text-lg font-extrabold tracking-[-0.03em]">zelafy</span>
      </div>
    </footer>
  `,
})
export class SiteFooter {}
