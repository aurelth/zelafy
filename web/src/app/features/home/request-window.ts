import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { CardOption, OptionCards } from '../../shared/ui/option-cards/option-cards';
import { Overlay } from '../../shared/ui/overlay/overlay';
import { TextField } from '../../shared/ui/text-field/text-field';
import { formatPostalCode } from '../../shared/util/postal-code';
import { WaitingCard } from '../waiting-list/waiting-card';
import { FoundAddress } from './found-address';
import { RequestDesk } from './request-desk';

/**
 * A janela que abre ao tocar numa categoria da Home (desenho aprovado em 2026-12-26): "O que precisa ser feito?" e o CEP.
 * Se o Zelafy ainda não atende a cidade, a mesma janela oferece a lista de espera. Cada passo tem o seu `zf-overlay`, para
 * o foco ir ao começo do passo novo e, ao fechar, voltar ao cartão tocado.
 */
@Component({
  selector: 'zf-request-window',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, FoundAddress, Icon, Notice, OptionCards, Overlay, TextField, WaitingCard],
  host: { class: 'contents' },
  template: `
    @switch (desk.step()) {
      @case ('pick') {
        <zf-overlay labelledBy="request-title" (dismissed)="desk.close()">
          <form class="flex flex-col gap-4 md:gap-5" novalidate (submit)="submit($event)">
            @if (desk.category(); as category) {
              <div class="flex items-center gap-3">
                <span
                  class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-xl"
                >
                  <zf-icon [name]="category.icon" [size]="22" [strokeWidth]="1.8" />
                </span>
                <h2
                  id="request-title"
                  class="m-0 min-w-0 text-[22px] leading-[1.2] tracking-[-0.02em] break-words"
                >
                  {{ category.name }}
                </h2>
              </div>
            }
            <div class="flex flex-col gap-2">
              <h3 id="service-title" class="m-0 text-base tracking-[-0.02em]">
                O que precisa ser feito?
              </h3>
              <zf-option-cards
                single
                labelledBy="service-title"
                [describedBy]="desk.serviceMissing() ? 'service-problem' : null"
                [options]="services()"
                [value]="chosen()"
                (valueChange)="desk.chooseService($event[0])"
              />
              @if (desk.serviceMissing()) {
                <zf-notice id="service-problem" kind="error">Escolha o serviço.</zf-notice>
              }
            </div>
            <div class="flex flex-col gap-2">
              <h3 class="m-0 text-base tracking-[-0.02em]">Onde vai ser?</h3>
              <zf-text-field
                label="CEP"
                inputmode="numeric"
                autocomplete="postal-code"
                placeholder="89010-000"
                [formatter]="format"
                [value]="desk.postalCode()"
                [invalid]="desk.postalCodeProblem() !== null"
                [describedBy]="desk.postalCodeProblem() ? 'cep-problem' : null"
                (valueChange)="desk.writePostalCode($event)"
              />
              <zf-found-address />
              @if (desk.postalCodeProblem(); as text) {
                <zf-notice id="cep-problem" kind="error">{{ text }}</zf-notice>
              }
            </div>
            <div class="flex gap-2.5">
              <button
                type="button"
                zfButton="outline"
                class="h-[54px] min-w-0 flex-1 rounded-[14px] px-0 text-base"
                (click)="desk.close()"
              >
                Cancelar
              </button>
              <button
                type="submit"
                zfButton
                class="min-w-0 flex-1 px-0 font-extrabold"
                [attr.aria-busy]="desk.busy() ? 'true' : null"
              >
                Continuar
              </button>
            </div>
          </form>
        </zf-overlay>
      }
      @case ('outside') {
        <zf-overlay labelledBy="waiting-title" (dismissed)="desk.close()">
          <zf-waiting-card
            [city]="city()"
            [joined]="false"
            [busy]="desk.busy()"
            [problem]="desk.joinProblem()"
            (joining)="desk.join()"
            (changed)="desk.changePostalCode()"
          />
        </zf-overlay>
      }
      @case ('joined') {
        <zf-overlay labelledBy="waiting-title" (dismissed)="desk.close()">
          <zf-waiting-card [city]="city()" [joined]="true" (left)="desk.close()" />
        </zf-overlay>
      }
    }
  `,
})
export class RequestWindow {
  protected readonly desk = inject(RequestDesk);
  protected readonly format = formatPostalCode;

  protected readonly services = computed<readonly CardOption[]>(
    () =>
      this.desk.category()?.services.map(({ code, name }) => ({ value: code, label: name })) ?? [],
  );
  protected readonly chosen = computed(() => {
    const service = this.desk.service();
    return service ? [service.code] : [];
  });
  protected readonly city = computed(() => this.desk.address()?.city ?? '');

  protected submit(event: Event): void {
    event.preventDefault();
    void this.desk.proceed();
  }
}
