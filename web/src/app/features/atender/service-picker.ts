import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { CatalogCategory } from '../../core/catalog/catalog.models';
import { CheckOption } from '../../shared/ui/check-list/check-list';
import { CardOption, OptionCards } from '../../shared/ui/option-cards/option-cards';
import { PillChecks } from '../../shared/ui/pill-checks/pill-checks';

interface Group {
  readonly code: string;
  readonly name: string;
  readonly options: readonly CheckOption[];
  readonly chosen: readonly string[];
}

/**
 * "Que serviços você faz?" (desenho aprovado em 2026-12-26): os cartões das categorias e, embaixo, os serviços de cada
 * categoria escolhida. Escolher a categoria marca todos os serviços dela, e a pessoa tira o que não faz; tirar o último
 * tira a categoria. O que sai daqui são só os códigos dos serviços, na ordem do catálogo.
 */
@Component({
  selector: 'zf-service-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [OptionCards, PillChecks],
  host: { class: 'flex flex-col gap-3' },
  template: `
    <zf-option-cards
      [labelledBy]="labelledBy()"
      [describedBy]="describedBy()"
      [options]="cards()"
      [value]="chosenCategories()"
      (valueChange)="chooseCategories($event)"
    />
    @if (groups().length > 0) {
      <div class="border-line bg-surface flex flex-col rounded-[18px] border">
        <p class="text-ink-muted m-0 px-4 pt-4 text-sm leading-[1.45]">
          Já marcamos tudo. Tire o que você não faz.
        </p>
        @for (group of groups(); track group.code) {
          <div class="flex flex-col gap-2.5 p-4">
            <h3 [id]="'group-' + group.code" class="m-0 text-base tracking-[-0.02em]">
              {{ group.name }}
            </h3>
            <zf-pill-checks
              [labelledBy]="'group-' + group.code"
              [options]="group.options"
              [value]="group.chosen"
              (valueChange)="chooseServices(group, $event)"
            />
          </div>
        }
      </div>
    }
  `,
})
export class ServicePicker {
  readonly categories = input.required<readonly CatalogCategory[]>();
  /** Os códigos dos serviços escolhidos, na ordem do catálogo. */
  readonly value = model<readonly string[]>([]);
  readonly labelledBy = input<string | null>(null);
  readonly describedBy = input<string | null>(null);

  protected readonly cards = computed<readonly CardOption[]>(() =>
    this.categories().map(({ code, name, icon }) => ({ value: code, label: name, icon })),
  );

  protected readonly groups = computed<readonly Group[]>(() =>
    this.categories()
      .map((category) => ({
        code: category.code,
        name: category.name,
        options: category.services.map(({ code, name }) => ({ value: code, label: name })),
        chosen: category.services
          .map((service) => service.code)
          .filter((code) => this.value().includes(code)),
      }))
      .filter((group) => group.chosen.length > 0),
  );

  protected readonly chosenCategories = computed(() => this.groups().map((group) => group.code));

  protected chooseCategories(codes: readonly string[]): void {
    const before = this.chosenCategories();
    this.emit((category) => {
      if (!codes.includes(category.code)) {
        return [];
      }
      const all = category.services.map((service) => service.code);
      return before.includes(category.code)
        ? all.filter((code) => this.value().includes(code))
        : all;
    });
  }

  protected chooseServices(group: Group, codes: readonly string[]): void {
    this.emit((category) =>
      category.services
        .map((service) => service.code)
        .filter((code) => (category.code === group.code ? codes : this.value()).includes(code)),
    );
  }

  private emit(servicesOf: (category: CatalogCategory) => readonly string[]): void {
    this.value.set(this.categories().flatMap(servicesOf));
  }
}
