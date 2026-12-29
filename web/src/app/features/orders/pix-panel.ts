import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { encode } from 'uqr';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { formatMoney } from '../../shared/util/money';
import { Hire } from './hire.models';
import { OrderStatusChip } from './order-status-chip';
import { hourText } from './order-texts';
import { TestBox } from './test-box';

/** O Pix à espera (desenho aprovado em 2026-12-28): o QR Code, o código para copiar e até quando ele vale. */
@Component({
  selector: 'zf-pix-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, OrderStatusChip, TestBox],
  host: { class: 'flex flex-col gap-3.5 md:gap-5' },
  template: `
    <section
      aria-label="O Pix"
      class="border-line bg-surface flex flex-col gap-5 rounded-[18px] border p-5"
    >
      <div class="flex items-start justify-between gap-3">
        <div class="flex flex-col gap-2">
          <zf-order-status-chip status="paying" />
          <span class="text-ink-muted text-sm leading-[1.45]"
            >Este código vale por 30 minutos, até {{ until() }}.</span
          >
        </div>
        <span
          class="text-2xl font-extrabold tracking-[-0.03em] whitespace-nowrap md:text-[28px] md:leading-[1.2]"
          >{{ amount() }}</span
        >
      </div>
      <div class="flex flex-col items-center gap-[18px] md:flex-row md:items-start md:gap-7">
        <svg
          role="img"
          aria-label="QR Code do Pix"
          class="border-line size-[218px] flex-none rounded-[15px] border bg-white"
          [attr.viewBox]="'0 0 ' + qr().size + ' ' + qr().size"
          shape-rendering="crispEdges"
        >
          <path fill="#0c1343" [attr.d]="qr().path" />
        </svg>
        <div class="flex w-full min-w-0 flex-col gap-3.5 md:flex-1">
          <ol class="m-0 list-decimal pl-5 text-[15px] leading-[1.6]">
            <li>Abra o aplicativo do seu banco.</li>
            <li>Escolha Pix e leia o QR Code, ou cole o código.</li>
            <li>Confira o valor e confirme.</li>
          </ol>
          <span
            class="bg-surface-soft text-ink-muted block rounded-xl px-3.5 py-3 text-[13px] leading-[1.4] [overflow-wrap:anywhere] select-all"
            >{{ hire().pixCode }}</span
          >
          <button type="button" zfButton class="gap-2 font-extrabold" (click)="copy()">
            <zf-icon [name]="copied() ? 'check' : 'copy'" />
            <span aria-live="polite">{{
              copied() ? 'Código copiado' : 'Copiar o código Pix'
            }}</span>
          </button>
          @if (copyFailed()) {
            <zf-notice kind="error"
              >O navegador não deixou copiar. Toque no código acima e copie.</zf-notice
            >
          }
        </div>
      </div>
    </section>
    <p class="text-ink-muted m-0 flex items-start gap-2 text-sm leading-[1.45]" role="status">
      <zf-icon name="clock" [size]="18" class="text-link" />
      Esperando o pagamento. Assim que ele cair, esta tela muda sozinha.
    </p>
    <button
      type="button"
      zfButton="outline"
      class="h-[54px] w-full rounded-[14px] text-base"
      (click)="back.emit()"
    >
      Trocar a forma de pagamento
    </button>
    @if (hire().simulated) {
      <zf-test-box>
        Pagamento de teste: este código não é de um Pix de verdade. Escolha o que o banco responde.
        <span class="flex gap-2.5">
          <button type="button" zfButton="outline" [class]="test" (click)="simulated.emit(true)">
            Pix pago
          </button>
          <button type="button" zfButton="outline" [class]="test" (click)="simulated.emit(false)">
            Prazo acabou
          </button>
        </span>
      </zf-test-box>
    }
  `,
})
export class PixPanel {
  readonly hire = input.required<Hire>();
  readonly back = output();
  readonly simulated = output<boolean>();

  protected readonly test = 'text-ink h-[46px] min-w-0 flex-1 rounded-xl px-0 text-sm';
  protected readonly copied = signal(false);
  protected readonly copyFailed = signal(false);
  protected readonly until = computed(() => hourText(this.hire().expiresAt));
  protected readonly amount = computed(() => formatMoney(this.hire().amountCents));
  /** Os quadradinhos do QR Code, com a margem clara que o leitor do banco pede. */
  protected readonly qr = computed(() => {
    const { data, size } = encode(this.hire().pixCode ?? '', { border: 2, ecc: 'M' });
    const path = data
      .flatMap((row, y) => row.map((dark, x) => (dark ? `M${x} ${y}h1v1h-1z` : '')))
      .join('');
    return { size, path };
  });

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.hire().pixCode ?? '');
      this.copied.set(true);
      this.copyFailed.set(false);
    } catch {
      this.copyFailed.set(true);
    }
  }
}
