import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Switch } from '../../../shared/ui/switch/switch';
import { AdminCity } from './admin-catalog.models';
import { CatalogDesk } from './catalog-desk';
import { counted, waitingText } from './catalog-format';

/** As cidades atendidas (desenho aprovado em 2026-12-26), com a chave de ligar e quantos profissionais há em cada uma. */
@Component({
  selector: 'zf-city-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Switch],
  host: { class: 'flex max-w-[760px] flex-col gap-3' },
  template: `
    <div class="flex flex-wrap items-center justify-between gap-3">
      <p class="text-ink-muted m-0 flex-[1_1_320px] text-sm leading-normal">
        Onde os clientes podem pedir e os profissionais podem atender. Quem pede de uma cidade
        desligada ou fora da lista vai para a lista de espera.
      </p>
      <button
        type="button"
        zfButton="compact"
        class="h-11 text-sm"
        (click)="desk.searchingCity.set(true)"
      >
        + Nova cidade
      </button>
    </div>
    <ul class="border-line bg-surface m-0 list-none overflow-hidden rounded-[18px] border p-0">
      @for (city of desk.cities(); track city.code) {
        <li
          class="border-line flex min-h-[68px] items-center gap-3.5 px-4 py-2.5 not-first:border-t md:px-5"
        >
          <div class="flex min-w-0 flex-1 flex-col gap-0.5">
            <span class="text-base font-bold">{{ city.name }}, {{ city.state }}</span>
            <span class="text-ink-muted text-[13px] leading-[1.4]">{{ summary(city) }}</span>
          </div>
          <span
            class="text-[13px] font-bold"
            [class]="city.active ? 'text-on-verified' : 'text-ink-muted'"
            aria-hidden="true"
            >{{ city.active ? 'Ligada' : 'Desligada' }}</span
          >
          <zf-switch
            [checked]="city.active"
            [label]="'Atender em ' + city.name"
            (flipped)="desk.flipCity(city)"
          />
        </li>
      }
    </ul>
  `,
})
export class CityList {
  protected readonly desk = inject(CatalogDesk);

  /** A lista de espera só interessa enquanto a cidade está desligada: ligar é o que a esvazia. */
  protected summary(city: AdminCity): string {
    const people = counted(city.professionals, 'profissional', 'profissionais');
    const text = city.active ? people : `${people} · ${waitingText(city.waiting)}`;
    return text.charAt(0).toUpperCase() + text.slice(1);
  }
}
