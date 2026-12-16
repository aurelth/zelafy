import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthApi } from '../../core/auth/auth.api';
import { AuthStore } from '../../core/auth/auth.store';
import { isProfessional, roleLabels } from '../../core/auth/roles';
import { toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { TextField } from '../../shared/ui/text-field/text-field';

type NameProblem = 'empty' | 'invalid';

const NAME_MIN_LENGTH = 2;
const NAME_MAX_LENGTH = 80;

/**
 * "Editar perfil" (desenho aprovado em 2026-12-15): o nome pode ser trocado; o celular aparece trancado (ele é o
 * acesso da conta e só o suporte troca) e o tipo de conta só é mostrado. Sem barra de abas no celular: a tela é
 * uma continuação do Perfil, com o botão de voltar no lugar do título solto.
 *
 * Salvar sem ter mudado nada só volta ao Perfil, sem chamar a API. Depois de salvar, o Perfil já mostra o nome novo.
 */
@Component({
  selector: 'zf-edit-profile-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, RouterLink, SiteFooter, SiteHeader, TextField],
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[688px] flex-1 flex-col gap-4 px-5 pt-3 pb-6 md:gap-5 md:px-6 md:pt-12 md:pb-16"
    >
      <div class="flex items-center gap-3 md:flex-col md:items-start md:gap-5">
        <a
          zfButton="square"
          routerLink="/perfil"
          aria-label="Voltar para o Perfil"
          class="md:hidden"
        >
          <zf-icon name="chevron-left" />
        </a>
        <a
          routerLink="/perfil"
          aria-label="Voltar para o Perfil"
          class="text-ink-muted hover:text-ink hidden items-center gap-1 text-sm leading-[normal] font-bold md:inline-flex"
        >
          <zf-icon name="chevron-left" [size]="18" />
          Perfil
        </a>
        <h1 class="m-0 text-[22px] leading-[1.15] md:text-4xl md:leading-[1.1]">Editar perfil</h1>
      </div>

      @if (auth.user(); as user) {
        <form class="flex flex-col gap-4 md:gap-5" novalidate (submit)="submit($event)">
          <div class="flex flex-col gap-1.5">
            <zf-text-field
              label="Nome completo"
              autocomplete="name"
              placeholder="Nome e sobrenome"
              [maxlength]="maxLength"
              [invalid]="nameProblem() !== null"
              [describedBy]="nameProblem() === null ? null : 'name-problem'"
              [value]="name()"
              (valueChange)="setName($event)"
            />
            @if (nameText(); as text) {
              <zf-notice id="name-problem" kind="error">{{ text }}</zf-notice>
            }
          </div>

          <div class="flex flex-col gap-1.5">
            <label for="phone" class="text-ink-muted text-xs leading-[normal] font-bold"
              >Celular</label
            >
            <div class="relative">
              <input
                id="phone"
                type="text"
                readonly
                aria-describedby="phone-help"
                [value]="user.maskedPhone"
                class="border-line bg-chip text-ink-muted box-border h-[60px] w-full rounded-[14px] border-[1.5px] pr-12 pl-4 text-[17px] font-semibold outline-none"
              />
              <zf-icon
                name="lock"
                [size]="18"
                class="text-ink-muted pointer-events-none absolute top-1/2 right-4 -translate-y-1/2"
              />
            </div>
            <span id="phone-help" class="text-ink-muted text-[13px] leading-[1.4]">
              O celular é o seu acesso e não pode ser trocado aqui. Para trocar, fale com o suporte.
            </span>
          </div>

          <section
            aria-labelledby="account-type"
            class="border-line bg-surface flex flex-col gap-2.5 rounded-[18px] border p-4"
          >
            <span id="account-type" class="text-sm leading-[normal] font-extrabold"
              >Tipo de conta</span
            >
            <ul class="m-0 flex list-none gap-1.5 p-0">
              @for (role of roles(); track role) {
                <li
                  class="bg-chip text-on-chip flex h-[26px] items-center rounded-[13px] px-2.5 text-xs font-bold"
                >
                  {{ role }}
                </li>
              }
            </ul>
            @if (!professional()) {
              <span class="text-ink-muted text-[13px] leading-[1.4]">
                Para atender clientes, use “Quero atender” no seu perfil.
              </span>
            }
          </section>

          @if (failed()) {
            <zf-notice kind="error">
              Não conseguimos salvar agora. Confira sua conexão e tente de novo.
            </zf-notice>
          }

          <div class="mt-1 flex flex-col gap-2.5 md:flex-row md:gap-3">
            <button
              zfButton
              type="submit"
              class="h-14 rounded-[14px] font-extrabold md:w-auto md:px-7"
              [attr.aria-busy]="busy() || null"
            >
              Salvar alterações
            </button>
            <a
              zfButton="outline"
              routerLink="/perfil"
              class="h-[54px] w-full rounded-[14px] text-base md:h-14 md:w-auto md:px-7"
            >
              Cancelar
            </a>
          </div>
        </form>
      } @else {
        <zf-notice kind="error">Não deu para carregar seus dados agora.</zf-notice>
      }
    </main>
    <zf-site-footer />
  `,
})
export class EditProfilePage {
  protected readonly auth = inject(AuthStore);
  private readonly api = inject(AuthApi);
  private readonly router = inject(Router);

  protected readonly maxLength = NAME_MAX_LENGTH;

  /** O que a pessoa digitou; nulo enquanto ela não mexeu, e aí o campo mostra o nome de hoje. */
  private readonly draft = signal<string | null>(null);
  protected readonly nameProblem = signal<NameProblem | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);

  protected readonly name = computed(() => this.draft() ?? this.auth.user()?.name ?? '');
  protected readonly roles = computed(() => roleLabels(this.auth.user()?.roles));
  protected readonly professional = computed(() => isProfessional(this.auth.user()?.roles));

  protected readonly nameText = computed(() => {
    switch (this.nameProblem()) {
      case 'empty':
        return 'Digite seu nome para salvar.';
      case 'invalid':
        return 'Confira o nome: use só letras, com pelo menos 2 caracteres.';
      default:
        return null;
    }
  });

  constructor() {
    if (!this.auth.user()) {
      void this.auth.loadUser();
    }
  }

  protected setName(name: string): void {
    this.draft.set(name);
    this.nameProblem.set(null);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    const user = this.auth.user();
    if (this.busy() || !user) {
      return;
    }
    const name = this.name().trim();
    if (name.length < NAME_MIN_LENGTH) {
      this.nameProblem.set('empty');
      return;
    }
    if (name === user.name) {
      await this.router.navigateByUrl('/perfil');
      return;
    }

    this.busy.set(true);
    this.failed.set(false);
    try {
      this.auth.setUser(await this.api.updateProfile({ name }));
      await this.router.navigateByUrl('/perfil');
    } catch (error: unknown) {
      if (toProblem(error).status === 400) {
        this.nameProblem.set('invalid');
      } else {
        this.failed.set(true);
      }
    } finally {
      this.busy.set(false);
    }
  }
}
