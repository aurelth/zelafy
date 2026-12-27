import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Button } from '../../shared/ui/button/button';
import { Notice } from '../../shared/ui/notice/notice';

/** No lugar dos cartões de serviço quando o catálogo não chega: diz o que houve e deixa tentar de novo. */
@Component({
  selector: 'zf-services-missing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Notice],
  host: { class: 'flex flex-col items-start gap-3' },
  template: `
    <zf-notice kind="error">Não deu para carregar os serviços agora.</zf-notice>
    <button type="button" zfButton="outline" (click)="catalog.load()">Tentar de novo</button>
  `,
})
export class ServicesMissing {
  protected readonly catalog = inject(CatalogStore);
}
