import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { TextArea } from '../../../shared/ui/text-area/text-area';
import { TextField } from '../../../shared/ui/text-field/text-field';
import { CATEGORY_ICONS, LIMITS } from './admin-catalog.models';
import { CatalogDesk } from './catalog-desk';
import { FormHeading } from './form-heading';

/**
 * O formulário de uma categoria (desenho aprovado em 2026-12-26): nome, a frase do cartão da Home, o ícone e, se ela já
 * existe, o lugar na Home (que muda na hora, sem esperar "Salvar").
 */
@Component({
  selector: 'zf-category-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, FormHeading, Icon, Notice, TextArea, TextField],
  host: { class: 'block' },
  template: `
    @let draft = desk.categoryDraft();
    @let saved = desk.openCategoryData();
    <form class="flex flex-col gap-5" novalidate (submit)="submit($event)">
      <zf-form-heading
        [title]="saved?.name ?? 'Nova categoria'"
        [active]="saved?.active ?? false"
      />

      <div class="flex flex-col gap-2">
        <zf-text-field
          label="Nome da categoria"
          placeholder="Ex.: Jardinagem"
          [maxlength]="limits.nameMax"
          [value]="draft.name"
          [invalid]="desk.nameError() !== null"
          [describedBy]="desk.nameError() ? 'name-problem' : null"
          (valueChange)="desk.writeCategory({ name: $event })"
        />
        @if (desk.nameError(); as text) {
          <zf-notice id="name-problem" kind="error">{{ text }}</zf-notice>
        }
      </div>

      <div class="flex flex-col gap-2">
        <zf-text-area
          label="Descrição curta (aparece no cartão da Home)"
          placeholder="Ex.: Corte de grama, poda e limpeza de jardim."
          [maxlength]="limits.descriptionMax"
          [value]="draft.description"
          [invalid]="desk.descriptionError() !== null"
          [describedBy]="desk.descriptionError() ? 'description-problem' : null"
          (valueChange)="desk.writeCategory({ description: $event })"
        />
        @if (desk.descriptionError(); as text) {
          <zf-notice id="description-problem" kind="error">{{ text }}</zf-notice>
        }
      </div>

      <fieldset class="m-0 flex min-w-0 flex-col gap-2 border-0 p-0">
        <legend class="text-ink-muted mb-2 p-0 text-xs font-bold">Ícone</legend>
        <div class="grid grid-cols-6 gap-[7px] md:grid-cols-[repeat(6,52px)] md:gap-2.5">
          @for (option of icons; track option.icon) {
            <label
              class="bg-surface-soft text-link has-checked:border-link has-focus-visible:outline-link relative flex h-[52px] cursor-pointer items-center justify-center rounded-[14px] border-2 border-transparent has-focus-visible:outline-3 has-focus-visible:outline-offset-2"
            >
              <input
                type="radio"
                name="category-icon"
                class="absolute inset-0 m-0 size-full cursor-pointer opacity-0"
                [attr.aria-label]="option.label"
                [checked]="draft.icon === option.icon"
                (change)="desk.writeCategory({ icon: option.icon })"
              />
              <zf-icon [name]="option.icon" [size]="22" />
            </label>
          }
        </div>
      </fieldset>

      @if (saved) {
        <div class="border-line flex items-center justify-between gap-3 border-t pt-4">
          <div class="flex flex-col gap-0.5">
            <span class="text-[15px] font-bold">Posição na Home</span>
            <span class="text-ink-muted text-sm" aria-live="polite"
              >{{ position() }}ª de {{ desk.categories().length }}</span
            >
          </div>
          <div class="flex gap-2">
            <button
              type="button"
              zfButton="square"
              aria-label="Subir"
              [attr.aria-disabled]="position() === 1 ? 'true' : null"
              (click)="desk.moveCategory(saved, -1)"
            >
              <zf-icon name="chevron-up" [strokeWidth]="2" />
            </button>
            <button
              type="button"
              zfButton="square"
              aria-label="Descer"
              [attr.aria-disabled]="position() === desk.categories().length ? 'true' : null"
              (click)="desk.moveCategory(saved, 1)"
            >
              <zf-icon name="chevron-down" [strokeWidth]="2" />
            </button>
          </div>
        </div>
      }

      <p class="bg-surface-soft m-0 rounded-[14px] px-4 py-3.5 text-sm leading-[1.45]">
        Uma categoria só pode ser ligada com pelo menos um serviço ligado dentro dela.
      </p>
      @if (desk.formError(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
      <div class="flex flex-col gap-2.5 md:flex-row">
        <button
          type="submit"
          zfButton
          class="font-extrabold md:w-auto md:px-6"
          [attr.aria-busy]="desk.busy() ? 'true' : null"
        >
          Salvar categoria
        </button>
        <button
          type="button"
          zfButton="outline"
          class="h-[54px] rounded-[14px] text-base md:px-6"
          (click)="desk.close()"
        >
          Cancelar
        </button>
      </div>
    </form>
  `,
})
export class CategoryForm {
  protected readonly desk = inject(CatalogDesk);
  protected readonly icons = CATEGORY_ICONS;
  protected readonly limits = LIMITS;

  protected readonly position = computed(
    () =>
      this.desk
        .categories()
        .findIndex((category) => category.code === this.desk.openCategoryData()?.code) + 1,
  );

  protected submit(event: Event): void {
    event.preventDefault();
    void this.desk.saveCategory();
  }
}
