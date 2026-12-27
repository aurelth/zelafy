import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Icon } from '../../shared/ui/icon/icon';
import { RequestDesk } from './request-desk';

/** Embaixo do CEP: o endereço achado, ou o aviso de que a busca está em andamento. */
@Component({
  selector: 'zf-found-address',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: { '[attr.role]': "live() ? 'status' : null", class: 'block empty:hidden' },
  template: `@if (desk.addressText(); as text) {
      <span class="flex items-start gap-1.5 text-sm leading-[1.4] font-semibold"
        ><zf-icon name="pin" [size]="18" class="text-link" />{{ text }}</span
      >
    } @else if (desk.searching()) {
      <span class="text-ink-muted text-sm leading-[1.4]">Procurando o endereço…</span>
    }`,
})
export class FoundAddress {
  /** O leitor de tela anuncia a mudança. Atrás da janela aberta, não: quem anuncia é o de dentro dela. */
  readonly live = input(true);

  protected readonly desk = inject(RequestDesk);
}
