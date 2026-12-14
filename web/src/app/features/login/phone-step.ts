import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStep, STEP_HOST_CLASS } from '../../shared/ui/auth-shell/auth-step';
import { StepHeading } from '../../shared/ui/auth-shell/step-heading';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { TextField } from '../../shared/ui/text-field/text-field';
import { formatPhone } from '../../shared/util/phone';
import { SMS_UNAVAILABLE_TEXT } from './login-texts';
import { LoginStore } from './login.store';

/** A área de toque dos links do texto legal chega a 44 px sem mexer no visual (o texto tem 12 px). */
const LEGAL_LINK =
  "text-link relative font-bold before:absolute before:-inset-x-1 before:-inset-y-3.5 before:content-['']";

@Component({
  selector: 'zf-phone-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: STEP_HOST_CLASS },
  imports: [AuthStep, StepHeading, TextField, Notice, Button, Icon, RouterLink],
  template: `
    <zf-auth-step (submitted)="store.submitPhone()">
      <zf-step-heading class="mt-2.5 md:mt-0" density="compact" title="Entre ou crie sua conta">
        Digite seu celular. Enviaremos um código de 6 dígitos para confirmar que é você.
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
          @case ('sms-unavailable') {
            <zf-notice id="phone-problem" kind="error">{{ smsUnavailable }}</zf-notice>
          }
          @default {
            <span class="text-ink-muted text-[12px]">Só números, com DDD.</span>
          }
        }
      </div>

      <p class="text-ink-muted m-0 text-[12px] leading-normal">
        Ao continuar, você aceita os
        <a [class]="legalLink" routerLink="/termos-de-uso" target="_blank" rel="noopener"
          >Termos de Uso</a
        >
        e a
        <a [class]="legalLink" routerLink="/politica-de-privacidade" target="_blank" rel="noopener"
          >Política de Privacidade</a
        >.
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

      <button zfActions zfButton type="submit" [attr.aria-busy]="store.busy() || null">
        {{ label() }}
      </button>
    </zf-auth-step>
  `,
})
export class PhoneStep {
  protected readonly store = inject(LoginStore);
  protected readonly format = formatPhone;
  protected readonly legalLink = LEGAL_LINK;
  protected readonly smsUnavailable = SMS_UNAVAILABLE_TEXT;

  protected readonly label = computed(() =>
    this.store.phoneProblem() === 'send-failed' || this.store.phoneProblem() === 'sms-unavailable'
      ? 'Tentar de novo'
      : 'Receber código',
  );
}
