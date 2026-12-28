import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { OrderDraft } from '../orders/order-draft';
import { HOME_CATEGORIES } from './home-content';

/** "Ver todos os 12 serviços": só quando nem todos cabem na Home. Abre o pedido em branco, com a lista inteira. */
@Component({
  selector: 'zf-all-services',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
  template: `
    @if (total() > limit) {
      <a
        zfButton="outline"
        routerLink="/pedir"
        class="h-[50px] w-full gap-2 rounded-[14px] md:h-[54px] md:w-auto md:px-6 md:text-base"
        (click)="draft.clear()"
      >
        Ver todos os {{ total() }} serviços
        <zf-icon name="chevron-right" [size]="18" />
      </a>
    }
  `,
})
export class AllServices {
  protected readonly draft = inject(OrderDraft);
  protected readonly limit = HOME_CATEGORIES;

  private readonly catalog = inject(CatalogStore);
  protected readonly total = computed(() => this.catalog.categories().length);
}
