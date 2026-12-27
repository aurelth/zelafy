import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { chosenCategories, cityLabels } from '../../core/catalog/catalog-texts';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { ProfessionalProfile } from '../atender/professional-profile.models';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';

/**
 * "Seu perfil de profissional" (desenho aprovado em 2026-12-15): o que o profissional escolheu no passo 1, como
 * os clientes vão ver. Quem faz tudo de uma categoria vê só o nome dela; senão, o nome e os serviços que faz
 * (2026-12-26). Tudo na ordem do catálogo e só o que está ligado nele; "Sobre você" só aparece se houver texto.
 * "Editar" leva ao passo 1.
 */
@Component({
  selector: 'zf-professional-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
  host: { class: 'block' },
  template: `
    <section
      aria-labelledby="professional-title"
      class="border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-4 md:p-5"
    >
      <div class="flex items-center justify-between gap-3">
        <div class="flex min-w-0 flex-col gap-0.5">
          <h2
            id="professional-title"
            class="m-0 text-lg leading-[normal] font-extrabold tracking-[-0.02em]"
          >
            Seu perfil de profissional
          </h2>
          <p class="text-ink-muted m-0 text-sm leading-[normal]">
            É o que os clientes veem no seu perfil.
          </p>
        </div>
        <a
          zfButton="outline"
          routerLink="/atender"
          aria-label="Editar perfil de profissional"
          class="hidden h-11 gap-2.5 rounded-[14px] text-base md:flex md:px-7"
        >
          <zf-icon name="pencil" [size]="18" />
          Editar
        </a>
      </div>

      <div class="bg-line h-px" aria-hidden="true"></div>

      <div class="flex flex-col gap-4">
        <div class="flex flex-col gap-2">
          <h3 class="text-ink-muted m-0 text-[13px] leading-[normal] font-bold tracking-normal">
            Serviços
          </h3>
          <ul class="m-0 flex list-none flex-wrap gap-2 p-0">
            @for (service of services(); track service.category.code) {
              <li
                class="bg-surface-soft text-ink flex min-h-9 items-center gap-2 rounded-xl px-3 py-1.5 text-sm leading-[1.35] font-bold"
              >
                <zf-icon [name]="service.category.icon" [size]="18" class="text-link" />
                {{ service.label }}
              </li>
            }
          </ul>
        </div>

        <div class="flex flex-col gap-2">
          <h3 class="text-ink-muted m-0 text-[13px] leading-[normal] font-bold tracking-normal">
            Cidades
          </h3>
          <ul class="m-0 flex list-none flex-wrap gap-2 p-0">
            @for (city of cities(); track city) {
              <li
                class="bg-surface-soft text-ink flex h-9 items-center gap-2 rounded-xl px-3 text-sm font-bold"
              >
                <zf-icon name="pin" [size]="18" class="text-link" />
                {{ city }}
              </li>
            }
          </ul>
        </div>

        @if (about(); as text) {
          <div class="flex flex-col gap-2">
            <h3 class="text-ink-muted m-0 text-[13px] leading-[normal] font-bold tracking-normal">
              Sobre você
            </h3>
            <p class="m-0 text-[15px] leading-normal break-words whitespace-pre-line">
              {{ text }}
            </p>
          </div>
        }
      </div>

      <a
        zfButton="outline"
        routerLink="/atender"
        class="h-[52px] gap-2.5 rounded-[14px] text-base md:hidden"
      >
        <zf-icon name="pencil" [size]="18" />
        Editar perfil de profissional
      </a>
    </section>
  `,
})
export class ProfessionalCard {
  readonly profile = input.required<ProfessionalProfile>();

  private readonly catalog = inject(CatalogStore);

  protected readonly services = computed(() =>
    chosenCategories(this.catalog.categories(), this.profile().services),
  );
  protected readonly cities = computed(() =>
    cityLabels(this.catalog.cities().filter((city) => this.profile().cities.includes(city.code))),
  );
  protected readonly about = computed(() => this.profile().about.trim());

  constructor() {
    void this.catalog.load();
  }
}
