import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Chip } from '../../../shared/ui/chip/chip';
import { Icon } from '../../../shared/ui/icon/icon';
import { Switch } from '../../../shared/ui/switch/switch';
import { HOME_CATEGORIES, onHome } from '../../home/home-content';
import { CatalogDesk } from './catalog-desk';
import { AdminCategory, AdminService } from './admin-catalog.models';
import { counted } from './catalog-format';

/**
 * As categorias na ordem da Home (desenho aprovado em 2026-12-26): cada uma abre e mostra os seus serviços, com a chave de
 * ligar em cada linha. Tocar num serviço, em "Novo serviço" ou em "Editar categoria" abre o formulário.
 */
@Component({
  selector: 'zf-category-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Chip, Icon, Switch],
  host: { class: 'flex flex-col gap-3' },
  template: `
    <div class="flex flex-col gap-2.5 md:flex-row md:items-center md:justify-between md:gap-3">
      <p class="text-ink-muted m-0 text-sm leading-[1.45]">
        Na ordem em que aparecem na Home. As {{ limit }} primeiras ligadas ficam nos cartões; as
        outras, em “Ver todos os serviços”.
      </p>
      <button
        type="button"
        zfButton="compact"
        class="h-[50px] flex-none text-sm md:h-11"
        (click)="desk.newCategory()"
      >
        + Nova categoria
      </button>
    </div>
    @for (category of desk.categories(); track category.code) {
      @let open = desk.expanded() === category.code;
      <div class="border-line bg-surface overflow-hidden rounded-[18px] border">
        <div class="flex items-center gap-2.5 p-3.5 md:gap-3 md:px-4">
          <button
            type="button"
            class="flex min-w-0 flex-1 cursor-pointer items-center gap-2.5 rounded-xl text-left md:gap-3"
            [attr.aria-expanded]="open"
            (click)="desk.toggleExpanded(category.code)"
          >
            <span
              class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-xl"
            >
              <zf-icon [name]="category.icon" [size]="22" />
            </span>
            <span class="flex min-w-0 flex-1 flex-col gap-0.5">
              <span class="text-base font-extrabold tracking-[-0.02em] break-words">{{
                category.name
              }}</span>
              <span class="text-ink-muted text-[13px]">{{ summary(category) }}</span>
              @if (!desk.isWide() && featured().has(category.code)) {
                <zf-chip tone="info" class="mt-1">Na Home</zf-chip>
              }
            </span>
            @if (desk.isWide() && featured().has(category.code)) {
              <zf-chip tone="info" class="self-center!">Na Home</zf-chip>
            }
            <zf-icon [name]="open ? 'chevron-up' : 'chevron-down'" [size]="18" [strokeWidth]="2" />
          </button>
          <zf-switch
            [checked]="category.active"
            [label]="'Mostrar ' + category.name + ' para os clientes'"
            (flipped)="desk.flipCategory(category)"
          />
        </div>
        @if (open) {
          <div class="border-line flex flex-col gap-0.5 border-t p-2">
            @for (service of category.services; track service.code) {
              <div
                class="flex items-center gap-3 rounded-xl pr-1.5 md:pr-2"
                [class.bg-surface-soft]="selected() === service.code"
              >
                <button
                  type="button"
                  class="flex min-h-[52px] min-w-0 flex-1 cursor-pointer flex-col justify-center gap-0.5 rounded-xl px-3 py-1.5 text-left"
                  [attr.aria-current]="selected() === service.code ? 'true' : null"
                  (click)="desk.openService(service.code)"
                >
                  <span class="text-[15px] font-bold break-words">{{ service.name }}</span>
                  <span class="text-ink-muted text-[13px]">{{ questions(service) }}</span>
                </button>
                <zf-switch
                  [checked]="service.active"
                  [label]="'Mostrar ' + service.name + ' para os clientes'"
                  (flipped)="desk.flipService(category, service)"
                />
              </div>
            }
            <div class="flex flex-wrap gap-1">
              <button
                type="button"
                zfButton="link"
                class="px-3 text-sm"
                (click)="desk.newService(category.code)"
              >
                + Novo serviço
              </button>
              <button
                type="button"
                zfButton="link"
                class="px-3 text-sm"
                (click)="desk.openCategory(category.code)"
              >
                Editar categoria
              </button>
            </div>
          </div>
        }
      </div>
    }
  `,
})
export class CategoryList {
  protected readonly desk = inject(CatalogDesk);

  protected readonly selected = computed(() => this.desk.openServiceData()?.code ?? null);

  protected readonly limit = HOME_CATEGORIES;
  /** As que têm cartão na Home agora. */
  protected readonly featured = computed(
    () =>
      new Set(
        onHome(this.desk.categories().filter(({ active }) => active)).map(({ code }) => code),
      ),
  );

  protected summary(category: AdminCategory): string {
    const services = counted(category.services.length, 'serviço', 'serviços');
    const people = counted(category.professionals, 'profissional', 'profissionais');
    return `${services} · ${people}`;
  }

  protected questions(service: AdminService): string {
    return counted(service.questions.length, 'pergunta própria', 'perguntas próprias');
  }
}
