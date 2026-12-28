import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { CardOption, OptionCards } from '../../shared/ui/option-cards/option-cards';
import { ServicesMissing } from '../home/services-missing';
import { OrderDraft } from './order-draft';

/** O serviço do pedido: o cartão com "Trocar" quando já foi escolhido, ou as duas listas para escolher. */
@Component({
  selector: 'zf-order-service',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, OptionCards, ServicesMissing],
  host: { class: 'flex flex-col gap-6.5 md:gap-7' },
  template: `
    @if (!draft.picking()) {
      <section
        aria-label="Serviço escolhido"
        class="border-line bg-surface flex items-center gap-3.5 rounded-[18px] border px-4 py-3.5"
      >
        <span
          class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-xl"
        >
          <zf-icon [name]="draft.category()!.icon" [size]="22" />
        </span>
        <span class="flex min-w-0 flex-1 flex-col gap-0.5">
          <span class="text-ink-muted text-[13px]">{{ draft.category()!.name }}</span>
          <span class="text-[17px] font-extrabold tracking-[-0.02em] break-words">{{
            draft.service()!.name
          }}</span>
        </span>
        <button
          type="button"
          zfButton="outline"
          class="h-11 flex-none px-4 text-sm"
          (click)="draft.change()"
        >
          Trocar
        </button>
      </section>
    } @else if (catalog.failed()) {
      <zf-services-missing />
    } @else {
      <section class="flex flex-col gap-3">
        <h2 id="order-category" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
          Qual serviço?
        </h2>
        <zf-option-cards
          single
          columns
          labelledBy="order-category"
          [describedBy]="categoryProblem() ? 'order-service-problem' : null"
          [options]="categories()"
          [value]="draft.category() ? [draft.category()!.code] : []"
          (valueChange)="draft.chooseCategory($event[0])"
        />
        @if (categoryProblem()) {
          <zf-notice id="order-service-problem" kind="error">{{
            draft.serviceProblem()
          }}</zf-notice>
        }
      </section>
      @if (draft.category(); as category) {
        <section class="flex flex-col gap-3">
          <h2 id="order-service" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
            O que precisa ser feito?
          </h2>
          <zf-option-cards
            single
            columns
            labelledBy="order-service"
            [describedBy]="draft.serviceProblem() ? 'order-service-problem' : null"
            [options]="services()"
            [value]="draft.service() ? [draft.service()!.code] : []"
            (valueChange)="draft.chooseService($event[0])"
          />
          @if (draft.serviceProblem(); as text) {
            <zf-notice id="order-service-problem" kind="error">{{ text }}</zf-notice>
          }
        </section>
      }
    }
  `,
})
export class OrderServicePicker {
  protected readonly draft = inject(OrderDraft);
  protected readonly catalog = inject(CatalogStore);

  /** Sem categoria, o que falta é dito embaixo da primeira lista; com ela, embaixo da segunda. */
  protected readonly categoryProblem = computed(
    () => this.draft.category() === null && this.draft.serviceProblem() !== null,
  );
  protected readonly categories = computed<readonly CardOption[]>(() =>
    this.catalog.categories().map(({ code, name, icon }) => ({ value: code, label: name, icon })),
  );
  protected readonly services = computed<readonly CardOption[]>(
    () =>
      this.draft.category()?.services.map(({ code, name }) => ({ value: code, label: name })) ?? [],
  );
}
