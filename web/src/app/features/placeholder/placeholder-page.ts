import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { Button } from '../../shared/ui/button/button';
import { Logo } from '../../shared/ui/logo/logo';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';

/**
 * Página provisória da raiz: existe só para o esqueleto ter o que mostrar e para quem entrou ver que entrou.
 * Sai quando a home do protótipo for implementada (depois de aprovada, regra 9).
 */
@Component({
  selector: 'zf-placeholder-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Logo, Button, RouterLink, ThemeToggle],
  host: { class: 'block' },
  template: `
    <main
      class="relative grid min-h-dvh place-items-center p-6"
      style="--zf-logo-ring: var(--zf-page)"
    >
      <zf-theme-toggle class="absolute top-5 right-5 md:right-6" />
      <div class="flex flex-col items-center gap-3 text-center">
        <zf-logo />
        @if (greeting(); as text) {
          <p class="text-ink m-0 text-lg font-bold">{{ text }}</p>
        }
        <p class="text-ink-muted m-0 text-sm font-semibold">Em construção</p>
        @if (auth.status() === 'authenticated') {
          <button zfButton="outline" type="button" (click)="auth.signOut()">Sair</button>
        } @else if (auth.status() === 'anonymous') {
          <a zfButton="outline" routerLink="/entrar">Entrar</a>
        }
      </div>
    </main>
  `,
})
export class PlaceholderPage {
  protected readonly auth = inject(AuthStore);

  /** "Olá, Marina": o primeiro nome de quem entrou. Sem o nome (a consulta falhou), só "Olá!". */
  protected readonly greeting = computed(() => {
    if (this.auth.status() !== 'authenticated') {
      return null;
    }
    const first = this.auth.user()?.name?.split(/\s+/)[0];
    return first ? `Olá, ${first}` : 'Olá!';
  });
}
