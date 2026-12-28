import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../../core/auth/auth.store';
import { isProfessional } from '../../../core/auth/roles';
import { firstName } from '../../util/person';
import { OwnAvatar } from '../avatar/avatar';
import { Icon } from '../icon/icon';

/**
 * O menu da conta do cabeçalho da web (desenho aprovado em 2026-12-14): o avatar (a foto ou as iniciais), o
 * primeiro nome e uma seta; aberto, mostra quem entrou, "Painel do profissional" (só para quem atende), "Meu perfil" e "Sair".
 *
 * Fecha com Esc (e devolve o foco ao botão), ao clicar fora, ao tirar o foco de dentro dele e ao escolher
 * um item. Sem o nome (a consulta de quem entrou falhou), o botão diz "Minha conta".
 */
@Component({
  selector: 'zf-user-menu',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, OwnAvatar, RouterLink],
  host: {
    class: 'relative block',
    '(document:click)': 'closeOnOutsideClick($event)',
    '(keydown.escape)': 'closeAndFocus()',
    '(focusout)': 'closeOnFocusLeave($event)',
  },
  template: `
    <button
      #trigger
      type="button"
      aria-haspopup="menu"
      class="border-line bg-surface text-ink hover:border-link box-border flex h-[46px] cursor-pointer items-center gap-2.5 rounded-xl border pr-3 pl-1.5 text-[15px] font-bold"
      [attr.aria-expanded]="open()"
      [attr.aria-label]="buttonLabel()"
      (click)="open.set(!open())"
    >
      <zf-own-avatar class="size-8 text-[13px]" />
      <span class="max-lg:hidden">{{ label() }}</span>
      <zf-icon [name]="open() ? 'chevron-up' : 'chevron-down'" [size]="18" />
    </button>

    @if (open()) {
      <div
        role="menu"
        aria-label="Conta"
        class="border-line bg-surface absolute top-[52px] right-0 z-20 box-border flex w-[272px] flex-col gap-0.5 rounded-2xl border p-2 shadow-[0_12px_32px_rgba(12,19,67,0.14)] dark:shadow-[0_12px_32px_rgba(0,0,0,0.45)]"
      >
        @if (auth.user(); as user) {
          <div class="border-line mb-1.5 flex flex-col gap-0.5 border-b px-3 pt-2.5 pb-3">
            <span class="text-ink text-[15px] font-extrabold">{{
              user.name ?? 'Minha conta'
            }}</span>
            <span class="text-ink-muted text-[13px]">{{ user.maskedPhone }}</span>
          </div>
        }
        @if (professional()) {
          <a role="menuitem" routerLink="/painel" [class]="itemClass" (click)="open.set(false)">
            <zf-icon name="orders" [strokeWidth]="1.8" />
            Painel do profissional
          </a>
        }
        <a role="menuitem" routerLink="/perfil" [class]="itemClass" (click)="open.set(false)">
          <zf-icon name="user" [strokeWidth]="1.8" />
          Meu perfil
        </a>
        <button role="menuitem" type="button" [class]="itemClass" (click)="signOut()">
          <zf-icon name="logout" [strokeWidth]="1.8" />
          Sair
        </button>
      </div>
    }
  `,
})
export class UserMenu {
  protected readonly auth = inject(AuthStore);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');

  protected readonly open = signal(false);
  protected readonly itemClass =
    'text-ink hover:bg-surface-soft flex h-11 w-full cursor-pointer items-center gap-3 rounded-[10px] px-3 text-left text-[15px] font-semibold';

  protected readonly professional = computed(() => isProfessional(this.auth.user()?.roles));
  private readonly first = computed(() => firstName(this.auth.user()?.name));
  protected readonly label = computed(() => this.first() ?? 'Minha conta');
  protected readonly buttonLabel = computed(() => {
    const first = this.first();
    return first ? `Menu da conta de ${first}` : 'Menu da conta';
  });

  protected closeOnOutsideClick(event: Event): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
    }
  }

  protected closeOnFocusLeave(event: FocusEvent): void {
    const next = event.relatedTarget as Node | null;
    if (this.open() && next && !this.host.nativeElement.contains(next)) {
      this.open.set(false);
    }
  }

  protected closeAndFocus(): void {
    if (this.open()) {
      this.open.set(false);
      this.trigger().nativeElement.focus();
    }
  }

  protected signOut(): void {
    this.open.set(false);
    void this.auth.signOut();
  }
}
