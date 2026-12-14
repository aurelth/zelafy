import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  untracked,
  viewChild,
} from '@angular/core';
import { AuthStep, STEP_HOST_CLASS } from '../../shared/ui/auth-shell/auth-step';
import { StepHeading } from '../../shared/ui/auth-shell/step-heading';
import { Button } from '../../shared/ui/button/button';
import { CodeField } from '../../shared/ui/code-field/code-field';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { formatClock } from '../../shared/util/countdown';
import { SMS_UNAVAILABLE_TEXT } from './login-texts';
import { CodeProblem, LoginStore } from './login.store';

const problemText = (problem: CodeProblem | null): string | null => {
  switch (problem?.kind) {
    case 'rejected':
      return `Código incorreto. Você ainda tem ${problem.attemptsLeft} ${problem.attemptsLeft === 1 ? 'tentativa' : 'tentativas'}.`;
    case 'expired':
      return 'Esse código expirou. Peça um novo para continuar.';
    case 'send-failed':
      return 'Não conseguimos enviar o SMS agora. Confira sua conexão e tente de novo.';
    case 'sms-unavailable':
      return SMS_UNAVAILABLE_TEXT;
    case 'verify-failed':
      return 'Não conseguimos confirmar o código agora. Confira sua conexão e tente de novo.';
    default:
      return null;
  }
};

const requestsLeftText = (left: number | null): string | null => {
  if (left === null) {
    return null;
  }
  if (left === 0) {
    return 'Você não pode pedir mais códigos nesta hora.';
  }
  return `Você pode pedir mais ${left} ${left === 1 ? 'código' : 'códigos'} nesta hora.`;
};

@Component({
  selector: 'zf-code-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: STEP_HOST_CLASS },
  imports: [AuthStep, StepHeading, CodeField, Notice, Button, Icon],
  template: `
    <zf-auth-step (submitted)="store.confirm()">
      <button
        type="button"
        zfButton="back"
        class="hidden self-start md:inline-flex"
        (click)="store.changeNumber()"
      >
        <zf-icon name="arrow-left" [size]="18" />
        Alterar número
      </button>

      <zf-step-heading class="mt-1.5 md:mt-0" title="Digite o código">
        Enviamos um SMS com o código para <b class="text-ink">{{ store.maskedPhone() }}</b>.
      </zf-step-heading>

      <button
        type="button"
        zfButton="link"
        class="-mt-3 self-start md:hidden"
        (click)="store.changeNumber()"
      >
        Alterar número
      </button>

      @if (store.resent()) {
        <zf-notice kind="info">Enviamos um novo código para {{ store.maskedPhone() }}.</zf-notice>
      }

      <zf-code-field
        [autofocus]="true"
        [status]="store.codeStatus()"
        [describedBy]="problem() === null ? null : 'code-problem'"
        [value]="store.code()"
        (valueChange)="store.setCode($event)"
      />

      @if (problem(); as text) {
        <zf-notice id="code-problem" kind="error">{{ text }}</zf-notice>
      }

      <div class="text-ink-muted text-center text-[14px]">
        @if (store.expired()) {
          <p class="m-0 leading-[1.45]">Por segurança, cada código vale por pouco tempo.</p>
        } @else if (store.waitingToResend()) {
          <p class="m-0">
            Reenviar código em <b class="text-ink tabular-nums">{{ clock() }}</b>
          </p>
        } @else {
          <button type="button" zfButton="link" class="px-4" (click)="store.resendCode()">
            Reenviar código
          </button>
        }
      </div>

      @if (requestsLeft(); as text) {
        <p class="text-ink-muted -mt-2 text-center text-[12px]">{{ text }}</p>
      }

      <button
        zfActions
        zfButton
        type="submit"
        [disabled]="!store.confirmReady()"
        [attr.aria-busy]="store.busy() || null"
      >
        {{ store.expired() ? 'Enviar novo código' : 'Confirmar' }}
      </button>
    </zf-auth-step>
  `,
})
export class CodeStep {
  protected readonly store = inject(LoginStore);
  private readonly codeField = viewChild(CodeField);

  protected readonly problem = computed(() => problemText(this.store.codeProblem()));
  protected readonly requestsLeft = computed(() =>
    this.store.resent() ? requestsLeftText(this.store.requestsLeft()) : null,
  );
  protected readonly clock = computed(() => formatClock(this.store.resend.remaining()));

  constructor() {
    // Cada pedido de código (e o "Confirmar" do mesmo código errado) devolve o foco ao campo.
    effect(() => {
      this.store.focusTick();
      untracked(() => {
        this.codeField()?.focus();
      });
    });
  }
}
