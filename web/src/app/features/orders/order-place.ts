import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { TextField } from '../../shared/ui/text-field/text-field';
import { formatPostalCode } from '../../shared/util/postal-code';
import { OrderDraft, PlaceProblem } from './order-draft';
import { ORDER_LIMITS } from './order.models';

const PROBLEM_ID = 'place-problem';

/** "Onde vai ser?": o CEP e o número, a rua e o bairro quando o CEP não os diz, e o complemento. */
@Component({
  selector: 'zf-order-place',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Notice, RouterLink, TextField],
  host: { class: 'flex flex-col gap-3' },
  template: `
    <h2 class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">Onde vai ser?</h2>
    <div class="flex gap-3 md:gap-4">
      <zf-text-field
        class="min-w-0 flex-1"
        label="CEP"
        inputmode="numeric"
        autocomplete="postal-code"
        placeholder="89010-000"
        [formatter]="format"
        [invalid]="wrong('postal-code')"
        [describedBy]="describedBy('postal-code')"
        [value]="draft.search.postalCode()"
        (valueChange)="draft.search.write($event)"
      />
      <zf-text-field
        class="min-w-0 flex-1"
        label="Número"
        placeholder="Ex.: 120"
        [maxlength]="limits.houseNumberMax"
        [invalid]="wrong('number')"
        [describedBy]="describedBy('number')"
        [(value)]="draft.number"
      />
    </div>
    <div role="status" class="empty:hidden">
      @if (draft.outside(); as address) {
        <div class="bg-accent-soft text-on-accent flex items-start gap-2.5 rounded-xl px-3.5 py-3">
          <zf-icon name="pin" [size]="18" class="mt-px" />
          <span class="text-sm leading-[1.45] font-semibold">
            Ainda não atendemos {{ address.city }}.
            <a [routerLink]="['/lista-de-espera', address.ibgeCode]" class="underline"
              >Entrar na lista de espera</a
            >
          </span>
        </div>
      } @else if (draft.search.addressText(); as text) {
        <span
          class="bg-info text-on-info flex items-center gap-2.5 rounded-xl px-3.5 py-3 text-sm leading-[1.4] font-semibold"
        >
          <zf-icon name="check" [size]="18" [strokeWidth]="2.4" />{{ text }}
        </span>
      } @else if (draft.search.searching()) {
        <span class="text-ink-muted text-sm leading-[1.4]">Procurando o endereço…</span>
      }
    </div>
    @if (draft.needsStreet() && !draft.outside()) {
      <span class="text-ink-muted text-[13px] leading-[1.4]"
        >Este CEP vale para a cidade toda. Diga a rua e o bairro.</span
      >
      <div class="flex flex-wrap gap-x-4 gap-y-3">
        <zf-text-field
          class="min-w-0 flex-[1_1_200px]"
          label="Rua"
          autocomplete="address-line1"
          placeholder="Ex.: Rua 240"
          [maxlength]="limits.streetMax"
          [invalid]="wrong('street') && !draft.street().trim()"
          [describedBy]="describedBy('street')"
          [(value)]="draft.street"
        />
        <zf-text-field
          class="min-w-0 flex-[1_1_200px]"
          label="Bairro"
          placeholder="Ex.: Meia Praia"
          [maxlength]="limits.streetMax"
          [invalid]="wrong('street') && !draft.neighborhood().trim()"
          [describedBy]="describedBy('street')"
          [(value)]="draft.neighborhood"
        />
      </div>
    }
    @if (draft.placeProblem(); as problem) {
      <zf-notice [id]="problemId" kind="error">{{ problem.text }}</zf-notice>
    }
    <zf-text-field
      label="Complemento (opcional)"
      placeholder="Ex.: Apto 302"
      [maxlength]="limits.complementMax"
      [(value)]="draft.complement"
    />
  `,
})
export class OrderPlace {
  protected readonly draft = inject(OrderDraft);
  protected readonly format = formatPostalCode;
  protected readonly limits = ORDER_LIMITS;
  protected readonly problemId = PROBLEM_ID;

  private readonly field = computed(() => this.draft.placeProblem()?.field ?? null);

  protected wrong(field: PlaceProblem['field']): boolean {
    return this.field() === field;
  }

  protected describedBy(field: PlaceProblem['field']): string | null {
    return this.wrong(field) ? PROBLEM_ID : null;
  }
}
