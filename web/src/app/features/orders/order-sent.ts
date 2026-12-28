import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from '../../shared/ui/button/button';
import { Chip } from '../../shared/ui/chip/chip';
import { Icon } from '../../shared/ui/icon/icon';
import { placeText, scheduleText, serviceText } from './order-texts';
import { Order } from './order.models';

/** "Pedido enviado": o que acontece agora e o resumo do que foi pedido. */
@Component({
  selector: 'zf-order-sent',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Chip, Icon, RouterLink],
  host: { class: 'border-line bg-surface flex flex-col gap-4 rounded-[18px] border p-5' },
  template: `
    <div class="flex items-start gap-3.5" role="status">
      <span
        class="bg-info text-on-info flex size-11 flex-none items-center justify-center rounded-full"
      >
        <zf-icon name="check" [size]="22" />
      </span>
      <div class="flex min-w-0 flex-col gap-1.5">
        <zf-chip tone="info">Enviado</zf-chip>
        <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">Pedido enviado</h2>
        <p class="text-ink-muted m-0 text-sm leading-normal">
          As propostas dos profissionais verificados de {{ order().address.city }} chegam em Meus
          pedidos, e você escolhe com calma.
        </p>
      </div>
    </div>
    <dl
      class="bg-surface-soft m-0 flex flex-col gap-1.5 rounded-[14px] px-4 py-3.5 text-sm leading-normal"
    >
      @for (row of rows(); track row.name) {
        <div>
          <dt class="inline font-bold">{{ row.name }}:</dt>
          <dd class="m-0 ml-1 inline">{{ row.text }}</dd>
        </div>
      }
    </dl>
    <div class="flex flex-col gap-2.5">
      <a zfButton="primary" routerLink="/meus-pedidos" class="h-14 font-extrabold">
        Ver meus pedidos
      </a>
      <a zfButton="outline" routerLink="/" class="h-[54px] w-full rounded-[14px] text-base">
        Voltar ao início
      </a>
    </div>
  `,
})
export class OrderSent {
  readonly order = input.required<Order>();

  protected readonly rows = computed(() => {
    const order = this.order();
    return [
      { name: 'Serviço', text: serviceText(order.service) },
      { name: 'Onde', text: placeText(order.address) },
      { name: 'Quando', text: scheduleText(order.schedule) },
    ];
  });
}
