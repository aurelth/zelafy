import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { AuthApi } from '../../core/auth/auth.api';
import { RoleCode } from '../../core/auth/auth.models';
import { currentReturnUrl } from '../../core/auth/return-url';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { AuthShell } from '../../shared/ui/auth-shell/auth-shell';
import { AuthStep } from '../../shared/ui/auth-shell/auth-step';
import { StepHeading } from '../../shared/ui/auth-shell/step-heading';
import { Button } from '../../shared/ui/button/button';
import { ChoiceGroup, ChoiceOption } from '../../shared/ui/choice-group/choice-group';
import { ConsentCheck } from '../../shared/ui/consent-check/consent-check';
import { Icon } from '../../shared/ui/icon/icon';
import { LegalLinks } from '../../shared/ui/legal-links/legal-links';
import { Notice } from '../../shared/ui/notice/notice';
import { TextField } from '../../shared/ui/text-field/text-field';

type NameProblem = 'empty' | 'invalid';

const NAME_MIN_LENGTH = 2;
const ACCEPT_PROBLEM_TEXT = 'Marque a caixa para continuar.';
const ACCEPT_NOTE = 'Guardamos a versão que você aceitou e a data.';
const NAME_MAX_LENGTH = 80;

const ROLES: readonly ChoiceOption[] = [
  {
    value: 'client',
    title: 'Quero contratar serviços',
    description: 'Peça orçamentos e pague com proteção.',
  },
  {
    value: 'professional',
    title: 'Quero oferecer serviços',
    description: 'Receba pedidos de clientes perto de você.',
  },
];

/**
 * "Complete seu cadastro": nome, como a pessoa vai começar e o aceite dos Termos de Uso e da Política de
 * Privacidade (desenho aprovado em 2026-12-18). Só para quem entrou e ainda não completou. A caixa de aceite
 * começa desmarcada e "Continuar" não fica desabilitado: sem marcar, o erro aparece ao tocar. O servidor grava
 * a versão dos textos e a data ao concluir o cadastro.
 */
@Component({
  selector: 'zf-signup-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AuthShell,
    AuthStep,
    StepHeading,
    TextField,
    ChoiceGroup,
    ConsentCheck,
    LegalLinks,
    Notice,
    Button,
    Icon,
  ],
  template: `
    <zf-auth-shell>
      <zf-auth-step (submitted)="submit()">
        <span
          class="bg-verified text-on-verified mt-1.5 inline-flex h-8 items-center gap-1.5 self-start rounded-full pr-3 pl-2.5 text-[13px] font-bold md:mt-0"
        >
          <zf-icon name="check-circle" [size]="16" />
          Celular confirmado
        </span>

        <zf-step-heading title="Complete seu cadastro">
          Falta pouco. Diga como podemos te chamar e como você vai usar o Zelafy.
        </zf-step-heading>

        <div class="flex flex-col gap-1.5">
          <zf-text-field
            label="Nome completo"
            autocomplete="name"
            placeholder="Nome e sobrenome"
            [maxlength]="maxLength"
            [autofocus]="true"
            [invalid]="nameProblem() !== null"
            [describedBy]="nameProblem() === null ? null : 'name-problem'"
            [value]="name()"
            (valueChange)="setName($event)"
          />
          @if (nameText(); as text) {
            <zf-notice id="name-problem" kind="error">{{ text }}</zf-notice>
          }
        </div>

        <zf-choice-group
          label="Como você vai usar o Zelafy?"
          [options]="roles"
          [value]="role()"
          (valueChange)="setRole($event)"
        />

        <zf-consent-check
          [checked]="accepted()"
          (checkedChange)="setAccepted($event)"
          [note]="acceptNote"
          [problem]="acceptProblem() ? acceptProblemText : null"
        >
          Li e aceito os <zf-legal-links />.
        </zf-consent-check>

        @if (failed()) {
          <zf-notice kind="error">
            Não conseguimos concluir o cadastro agora. Confira sua conexão e tente de novo.
          </zf-notice>
        }

        <button zfActions zfButton type="submit" [attr.aria-busy]="busy() || null">
          Continuar
        </button>
      </zf-auth-step>
    </zf-auth-shell>
  `,
})
export class SignupPage {
  private readonly api = inject(AuthApi);
  private readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly roles = ROLES;
  protected readonly maxLength = NAME_MAX_LENGTH;
  protected readonly acceptNote = ACCEPT_NOTE;
  protected readonly acceptProblemText = ACCEPT_PROBLEM_TEXT;

  protected readonly name = signal('');
  protected readonly role = signal<RoleCode>('client');
  protected readonly accepted = signal(false);
  protected readonly acceptProblem = signal(false);
  protected readonly nameProblem = signal<NameProblem | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);

  protected readonly nameText = computed(() => {
    switch (this.nameProblem()) {
      case 'empty':
        return 'Digite seu nome para continuar.';
      case 'invalid':
        return 'Confira o nome: use só letras, com pelo menos 2 caracteres.';
      default:
        return null;
    }
  });

  protected setName(name: string): void {
    this.name.set(name);
    this.nameProblem.set(null);
  }

  protected setAccepted(accepted: boolean): void {
    this.accepted.set(accepted);
    this.acceptProblem.set(false);
  }

  protected setRole(role: string | null): void {
    // As duas opções são os dois únicos valores possíveis; null nunca vem de um clique.
    if (role === 'client' || role === 'professional') {
      this.role.set(role);
    }
  }

  /** Para onde seguir ao terminar: o lugar de onde a pessoa veio (o "voltar" da URL, já conferido) ou o início. */
  private destination(): string {
    return currentReturnUrl(this.router) ?? '/';
  }

  protected async submit(): Promise<void> {
    if (this.busy()) {
      return;
    }
    const name = this.name().trim();
    // As duas conferências rodam juntas: quem esqueceu o nome e a caixa vê os dois avisos de uma vez.
    const nameMissing = name.length < NAME_MIN_LENGTH;
    const acceptMissing = !this.accepted();
    if (nameMissing) {
      this.nameProblem.set('empty');
    }
    if (acceptMissing) {
      this.acceptProblem.set(true);
    }
    if (nameMissing || acceptMissing) {
      return;
    }
    const destination = this.destination();

    this.busy.set(true);
    this.failed.set(false);
    try {
      this.auth.completeProfile(
        await this.api.completeProfile({ name, role: this.role(), acceptedTerms: true }),
      );
      await this.router.navigateByUrl(destination);
    } catch (error: unknown) {
      const problem = toProblem(error);
      if (problem.code === ProblemCodes.profileAlreadyCompleted) {
        // O cadastro já estava completo (outra aba, outro aparelho): é só seguir.
        await this.auth.loadUser();
        await this.router.navigateByUrl(destination);
      } else if (problem.status === 400 && problem.code !== ProblemCodes.roleInvalid) {
        this.nameProblem.set('invalid');
      } else {
        this.failed.set(true);
      }
    } finally {
      this.busy.set(false);
    }
  }
}
