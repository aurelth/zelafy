import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon, IconName } from '../icon/icon';
import { LogoLink } from '../logo-link/logo-link';

/** Um lugar do menu de um painel. */
export interface PanelSection {
  readonly label: string;
  readonly icon: IconName;
  readonly link: string;
  /** Qual tela é esta, se ela já existe; as outras levam ao "Em breve". */
  readonly place?: string;
}

/** O número amarelo de um lugar do menu; `label` diz ao leitor de tela o que ele conta. */
export interface PanelBadge {
  readonly place: string;
  readonly count: number;
  readonly label: string;
}

/**
 * A moldura dos painéis (o do Admin, aprovado em 2026-12-17, e o do profissional, em 2026-12-28): menu escuro na lateral no
 * computador; no celular, a barra de baixo. Quem usa põe o que vai no pé do menu (`panelFoot`) e na barra de cima do
 * celular (`panelTop`).
 */
@Component({
  selector: 'zf-panel-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, LogoLink, RouterLink],
  host: { class: 'bg-page text-ink flex min-h-dvh flex-col md:flex-row md:items-stretch' },
  template: `
    <aside
      [attr.aria-label]="menuLabel()"
      class="bg-panel hidden flex-none flex-col gap-7 px-4 py-6 text-white md:sticky md:top-0 md:flex md:h-dvh md:w-[250px]"
    >
      <zf-logo-link class="px-2" style="--zf-text: #ffffff; --zf-logo-ring: var(--zf-panel)" />
      <nav aria-label="Seções" class="flex flex-col gap-1.5">
        @for (section of side(); track section.label) {
          <a
            [routerLink]="section.link"
            class="flex h-12 items-center gap-3 rounded-xl px-3.5 text-[15px]"
            [class]="
              section.place === place()
                ? 'bg-panel-active font-bold text-white'
                : 'text-on-panel font-semibold'
            "
            [attr.aria-current]="section.place === place() ? 'page' : null"
          >
            <zf-icon [name]="section.icon" />
            {{ section.label }}
            @if (badge(); as mark) {
              @if (mark.place === section.place) {
                <span
                  class="bg-accent text-on-accent ml-auto flex h-[22px] min-w-[22px] items-center justify-center rounded-[11px] px-[7px] text-xs font-extrabold"
                  ><span class="sr-only">{{ mark.label }}: </span>{{ mark.count }}</span
                >
              }
            }
          </a>
        }
      </nav>
      <ng-content select="[panelFoot]" />
    </aside>

    <div class="flex min-w-0 flex-1 flex-col">
      <ng-content select="[panelTop]" />
      <main
        class="flex flex-1 flex-col gap-4 px-5 pt-4 pb-[calc(96px+env(safe-area-inset-bottom))] md:gap-6 md:p-8"
        [class]="topBar() ? '' : 'max-md:pt-5'"
      >
        <ng-content />
      </main>
    </div>

    <nav
      [attr.aria-label]="barLabel()"
      class="border-line bg-surface fixed inset-x-0 bottom-0 z-10 grid h-[calc(76px+env(safe-area-inset-bottom))] border-t pb-[env(safe-area-inset-bottom)] md:hidden"
      [style.grid-template-columns]="'repeat(' + bottom().length + ', minmax(0, 1fr))'"
    >
      @for (section of bottom(); track section.label) {
        <a
          [routerLink]="section.link"
          class="flex flex-col items-center justify-center gap-1 text-[11px]"
          [class]="
            section.place === place() ? 'text-link font-bold' : 'text-ink-muted font-semibold'
          "
          [attr.aria-current]="section.place === place() ? 'page' : null"
        >
          <span class="relative flex">
            <zf-icon [name]="section.icon" [size]="22" />
            @if (badge(); as mark) {
              @if (mark.place === section.place) {
                <span
                  class="bg-accent text-on-accent absolute -top-1.5 left-1/2 ml-1 flex h-[18px] min-w-[18px] items-center justify-center rounded-[9px] px-[5px] text-[11px] font-extrabold"
                  ><span class="sr-only">{{ mark.label }}: </span>{{ mark.count }}</span
                >
              }
            }
          </span>
          {{ section.label }}
        </a>
      }
    </nav>
  `,
})
export class PanelShell {
  readonly menuLabel = input.required<string>();
  readonly barLabel = input.required<string>();
  /** O menu do computador. */
  readonly side = input.required<readonly PanelSection[]>();
  /** A barra de baixo do celular. */
  readonly bottom = input.required<readonly PanelSection[]>();
  /** A tela aberta, marcada no menu. */
  readonly place = input.required<string>();
  readonly badge = input<PanelBadge | null>(null);
  /** O celular tem uma barra em cima: sem ela, o conteúdo ganha um respiro. */
  readonly topBar = input(true);
}
