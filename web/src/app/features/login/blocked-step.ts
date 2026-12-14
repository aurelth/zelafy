import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStep, STEP_HOST_CLASS } from '../../shared/ui/auth-shell/auth-step';
import { StepHeading } from '../../shared/ui/auth-shell/step-heading';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { formatClock } from '../../shared/util/countdown';
import { LoginStore } from './login.store';

/** O canal de suporte decidido pelo Aurel em 2026-12-13: por e-mail. */
export const SUPPORT_MAILTO = 'mailto:suporte@zelafy.com';

@Component({
  selector: 'zf-blocked-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: STEP_HOST_CLASS },
  imports: [AuthStep, StepHeading, Button, Icon, RouterLink],
  template: `
    <zf-auth-step>
      <div class="mt-9 flex flex-col items-start gap-[18px] md:mt-0 md:gap-5">
        <span
          class="bg-accent text-on-accent flex size-[72px] items-center justify-center rounded-3xl"
        >
          <zf-icon name="lock" [size]="34" />
        </span>
        <zf-step-heading density="airy" title="Muitas tentativas">{{ text() }}</zf-step-heading>
      </div>

      <div
        class="bg-surface md:bg-surface-soft border-line flex items-baseline justify-between gap-3 rounded-[18px] border p-4 md:px-[18px]"
      >
        <span class="text-ink-muted text-[14px]">Tente de novo em</span>
        <span
          role="timer"
          class="text-[30px] font-extrabold tracking-[-0.02em] tabular-nums md:text-[32px]"
        >
          {{ clock() }}
        </span>
      </div>

      @if (store.blockWait.remaining() === 0) {
        <button zfActions zfButton type="button" (click)="store.restart()">Tentar de novo</button>
      } @else {
        <a zfActions zfButton routerLink="/">Voltar ao início</a>
      }
      <a zfActions zfButton="link" [href]="support">Precisa de ajuda? Fale com o suporte</a>
    </zf-auth-step>
  `,
})
export class BlockedStep {
  protected readonly store = inject(LoginStore);
  protected readonly support = SUPPORT_MAILTO;

  protected readonly clock = computed(() => formatClock(this.store.blockWait.remaining()));
  protected readonly text = computed(() =>
    this.store.block() === 'address'
      ? 'Muitos pedidos deste endereço em pouco tempo. Tente de novo em instantes.'
      : 'Por segurança, pausamos o envio de códigos para este número. Você poderá tentar de novo em alguns minutos.',
  );
}
