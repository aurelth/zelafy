import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthStep, STEP_HOST_CLASS } from '../../shared/ui/auth-shell/auth-step';
import { StepHeading } from '../../shared/ui/auth-shell/step-heading';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { LegalLinks } from '../../shared/ui/legal-links/legal-links';
import { Notice } from '../../shared/ui/notice/notice';
import { TextField } from '../../shared/ui/text-field/text-field';
import { formatPhone } from '../../shared/util/phone';
import { SMS_UNAVAILABLE_TEXT } from './login-texts';
import { LoginStore } from './login.store';

@Component({
  selector: 'zf-phone-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: STEP_HOST_CLASS },
  imports: [AuthStep, StepHeading, TextField, Notice, Button, Icon, LegalLinks],
  template: `
    <zf-auth-step (submitted)="store.submitPhone()">
      <zf-step-heading class="mt-2.5 md:mt-0" density="compact" title="Entre ou crie sua conta">
        {{
          store.directly()
            ? 'Digite seu celular para entrar ou criar sua conta.'
            : 'Digite seu celular. Enviaremos um código de 6 dígitos para confirmar que é você.'
        }}
      </zf-step-heading>

      <div class="flex flex-col gap-1.5">
        <zf-text-field
          label="Celular"
          prefix="+55"
          type="tel"
          inputmode="tel"
          autocomplete="tel-national"
          placeholder="(47) 99999-9999"
          [autofocus]="true"
          [invalid]="store.phoneProblem() !== null"
          [describedBy]="store.phoneProblem() === null ? null : 'phone-problem'"
          [formatter]="format"
          [value]="store.phone()"
          (valueChange)="store.setPhone($event)"
        />
        @switch (store.phoneProblem()) {
          @case ('invalid') {
            <zf-notice id="phone-problem" kind="error">
              Confira o número: digite o DDD e os 9 dígitos do celular.
            </zf-notice>
          }
          @case ('send-failed') {
            <zf-notice id="phone-problem" kind="error">
              Não conseguimos enviar o SMS agora. Confira sua conexão e tente de novo.
            </zf-notice>
          }
          @case ('enter-failed') {
            <zf-notice id="phone-problem" kind="error">
              Não conseguimos entrar agora. Confira sua conexão e tente de novo.
            </zf-notice>
          }
          @case ('sms-unavailable') {
            <zf-notice id="phone-problem" kind="error">{{ smsUnavailable }}</zf-notice>
          }
          @default {
            <span class="text-ink-muted text-[12px]">Só números, com DDD.</span>
          }
        }
      </div>

      <p class="text-ink-muted m-0 text-[12px] leading-normal">
        Ao continuar, você aceita os <zf-legal-links />.
      </p>

      <div class="bg-brand flex items-start gap-3 rounded-[18px] p-4 text-white md:hidden">
        <zf-icon name="shield-check" [size]="26" class="text-accent mt-0.5" />
        <div class="flex flex-col gap-1">
          <span class="text-[15px] font-bold">Seu celular fica protegido</span>
          <span class="text-[13px] leading-[1.4]">
            O profissional só vê o seu contato depois do pagamento.
          </span>
        </div>
      </div>

      <button
        zfActions
        zfButton
        type="submit"
        [disabled]="store.directly() && !store.phoneReady()"
        [attr.aria-busy]="store.busy() || null"
      >
        {{ label() }}
      </button>
    </zf-auth-step>
  `,
})
export class PhoneStep {
  protected readonly store = inject(LoginStore);
  protected readonly format = formatPhone;
  protected readonly smsUnavailable = SMS_UNAVAILABLE_TEXT;

  protected readonly label = computed(() => {
    const problem = this.store.phoneProblem();
    if (problem !== null && problem !== 'invalid') {
      return 'Tentar de novo';
    }
    return this.store.directly() ? 'Entrar' : 'Receber código';
  });
}
