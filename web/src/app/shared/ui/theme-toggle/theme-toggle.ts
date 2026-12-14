import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ThemeStore } from '../../../core/theme/theme.store';
import { Button } from '../button/button';
import { Icon, IconName } from '../icon/icon';

/**
 * O botão que troca entre o tema claro e o escuro (desenho aprovado em 2026-12-14).
 *
 * É um quadrado de 46 px, igual ao botão de voltar, com canto de 14 px no celular e de 12 px na web.
 * Mostra o tema para onde o toque leva: a lua no claro (vai para o escuro) e o sol amarelo no escuro.
 * Enquanto a pessoa não escolhe, o app segue o aparelho; o primeiro toque grava a escolha (ThemeStore).
 */
@Component({
  selector: 'zf-theme-toggle',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon],
  host: { class: 'inline-flex' },
  template: `
    <button
      zfButton="square"
      type="button"
      [class]="classes()"
      [attr.aria-label]="label()"
      [attr.title]="label()"
      (click)="toggle()"
    >
      <zf-icon [name]="icon()" />
    </button>
  `,
})
export class ThemeToggle {
  private readonly themeStore = inject(ThemeStore);

  protected readonly dark = computed(() => this.themeStore.theme() === 'dark');
  protected readonly icon = computed<IconName>(() => (this.dark() ? 'sun' : 'moon'));
  protected readonly label = computed(() =>
    this.dark() ? 'Mudar para o tema claro' : 'Mudar para o tema escuro',
  );

  /** Hover e pressionado com o fundo suave (só em quem tem mouse, no hover); o sol é o amarelo da paleta. */
  protected readonly classes = computed(
    () =>
      `${this.dark() ? 'text-accent' : 'text-ink'} hover:bg-surface-soft active:bg-surface-soft active:scale-[0.96] md:rounded-xl`,
  );

  protected toggle(): void {
    this.themeStore.setMode(this.dark() ? 'light' : 'dark');
  }
}
