import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { AuthShell } from '../../shared/ui/auth-shell/auth-shell';
import { BlockedStep } from './blocked-step';
import { CodeStep } from './code-step';
import { LoginStore } from './login.store';
import { PhoneStep } from './phone-step';

/** "Entre ou crie sua conta": o mesmo caminho serve a quem já tem conta e a quem vai criar uma. */
@Component({
  selector: 'zf-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthShell, PhoneStep, CodeStep, BlockedStep],
  providers: [LoginStore],
  template: `
    <zf-auth-shell [showBack]="store.step() === 'code'" (back)="store.changeNumber()">
      @switch (store.step()) {
        @case ('phone') {
          <zf-phone-step />
        }
        @case ('code') {
          <zf-code-step />
        }
        @case ('blocked') {
          <zf-blocked-step />
        }
      }
    </zf-auth-shell>
  `,
})
export class LoginPage {
  protected readonly store = inject(LoginStore);
}
