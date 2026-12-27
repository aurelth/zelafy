import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  model,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Icon, IconName } from '../icon/icon';

export interface SelectOption {
  readonly value: string;
  readonly label: string;
  /** A linha de apoio embaixo do nome (opcional). */
  readonly hint?: string;
  /** O ícone no quadrado à esquerda (opcional). */
  readonly icon?: IconName;
}

/** Com mais opções do que isto, a lista ganha a busca no topo (regra da folha de controles aprovada). */
export const SEARCH_FROM = 5;

let nextId = 0;

/** A busca ignora acentos e maiúsculas: "eletr" acha "Elétrica". */
const plain = (text: string): string => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();

/**
 * A lista suspensa aprovada em 2026-12-15: o gatilho é um campo de 52 px com a escolha (ícone e nome) ou
 * o texto de apoio, e uma seta que gira ao abrir; o painel abre logo abaixo, com uma linha por opção (ícone,
 * nome, linha de apoio e um visto na escolhida) e fecha ao escolher. Com mais de cinco opções, o painel
 * ganha uma busca no topo.
 *
 * Teclado: com o foco no campo, setas abrem e movem a opção ativa, Início e Fim vão à primeira e à última,
 * Enter ou Espaço abrem e escolhem, Esc fecha e devolve o foco ao campo. Com a busca, o foco vai para ela
 * (digitar filtra, as setas e o Enter continuam valendo; Início, Fim e Espaço ficam para o texto).
 * Fecha também ao clicar fora e ao tirar o foco de dentro.
 *
 * Só a web por enquanto: no celular o desenho aprovado abre a lista como folha inferior, que ainda não
 * existe (nenhuma tela de celular usa esta lista hoje).
 */
@Component({
  selector: 'zf-select',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  styleUrl: './select.scss',
  host: {
    '(document:click)': 'closeOnOutsideClick($event)',
    '(focusout)': 'closeOnFocusLeave($event)',
  },
  template: `
    <label class="label" [for]="id">{{ label() }}</label>
    <div class="anchor">
      <button
        #trigger
        type="button"
        role="combobox"
        class="trigger"
        aria-haspopup="listbox"
        [id]="id"
        [class.open]="open()"
        [class.invalid]="invalid()"
        [attr.aria-invalid]="invalid() ? 'true' : null"
        [attr.aria-describedby]="describedBy()"
        [attr.aria-expanded]="open()"
        [attr.aria-controls]="open() ? listId : null"
        [attr.aria-activedescendant]="activeId()"
        (click)="toggle()"
        (keydown)="onKeydown($event)"
        (keyup.space)="$event.preventDefault()"
      >
        <span class="value">
          @if (selected(); as option) {
            @if (option.icon; as icon) {
              <span class="tile"><zf-icon [name]="icon" [size]="18" [strokeWidth]="1.8" /></span>
            }
            <span class="name">{{ option.label }}</span>
          } @else {
            <span class="placeholder">{{ placeholder() }}</span>
          }
        </span>
        <span class="chevron" [class.turned]="open()">
          <zf-icon name="chevron-down" [size]="22" [strokeWidth]="2" />
        </span>
      </button>

      @if (open()) {
        <div class="panel" (mousedown)="keepFocus($event)">
          @if (searchable()) {
            <div class="search">
              <zf-icon name="search" [size]="20" [strokeWidth]="2" />
              <input
                #search
                type="search"
                role="combobox"
                class="search-input"
                autocomplete="off"
                spellcheck="false"
                aria-autocomplete="list"
                aria-expanded="true"
                [attr.aria-controls]="listId"
                [attr.aria-activedescendant]="activeId()"
                [attr.aria-label]="searchLabel()"
                [attr.placeholder]="searchLabel()"
                [value]="query()"
                (input)="onSearch($event)"
                (keydown)="onKeydown($event)"
              />
            </div>
          }
          <div class="list" role="listbox" [id]="listId" [attr.aria-label]="label()">
            @for (option of shown(); track option.value; let i = $index) {
              <button
                #row
                type="button"
                role="option"
                tabindex="-1"
                class="option"
                [id]="optionId(i)"
                [class.rich]="!!option.icon || !!option.hint"
                [class.selected]="option.value === value()"
                [class.active]="keyboardActive() && i === activeIndex()"
                [attr.aria-selected]="option.value === value()"
                (click)="pick(option)"
              >
                @if (option.icon; as icon) {
                  <span class="tile"
                    ><zf-icon [name]="icon" [size]="22" [strokeWidth]="1.8"
                  /></span>
                }
                <span class="texts">
                  <span class="option-name">{{ option.label }}</span>
                  @if (option.hint; as hint) {
                    <span class="option-hint">{{ hint }}</span>
                  }
                </span>
                @if (option.value === value()) {
                  <span class="check"
                    ><zf-icon name="check" [size]="20" [strokeWidth]="2.6"
                  /></span>
                }
              </button>
            }
          </div>
          @if (shown().length === 0) {
            <div class="empty" aria-hidden="true">{{ emptyText() }}</div>
          }
          <span class="sr-only" role="status">{{ status() }}</span>
        </div>
      }
    </div>
  `,
})
export class Select {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private readonly searchBox = viewChild<ElementRef<HTMLInputElement>>('search');
  private readonly rows = viewChildren<ElementRef<HTMLButtonElement>>('row');

  protected readonly id = `zf-select-${nextId++}`;
  protected readonly listId = `${this.id}-list`;

  readonly label = input.required<string>();
  readonly options = input.required<readonly SelectOption[]>();
  /** O `value` da opção escolhida, ou `null` enquanto não houver escolha. */
  readonly value = model<string | null>(null);
  /** O texto do campo enquanto não há escolha. */
  readonly placeholder = input('Selecione');
  /** O que a busca diz e o que o leitor de tela lê nela ("Buscar serviço"). */
  readonly searchLabel = input('Buscar');
  readonly emptyText = input('Nenhum resultado encontrado.');
  readonly invalid = input(false);
  /** O id do aviso de erro, para o leitor de tela ligá-lo ao campo. */
  readonly describedBy = input<string | null>(null);

  protected readonly open = signal(false);
  protected readonly query = signal('');
  protected readonly activeIndex = signal(0);
  /** O anel da opção ativa só aparece depois de uma tecla: com o mouse, vale o fundo da linha. */
  protected readonly keyboardActive = signal(false);

  protected readonly searchable = computed(() => this.options().length > SEARCH_FROM);
  protected readonly selected = computed(
    () => this.options().find((option) => option.value === this.value()) ?? null,
  );
  protected readonly shown = computed(() => {
    const wanted = plain(this.query().trim());
    const all = this.options();
    return wanted ? all.filter((option) => plain(option.label).includes(wanted)) : all;
  });
  protected readonly activeId = computed(() =>
    this.open() && this.shown().length > 0 ? this.optionId(this.activeIndex()) : null,
  );
  /** Para o leitor de tela: quantos resultados a busca deixou (só com a busca aberta). */
  protected readonly status = computed(() => {
    if (!this.open() || !this.searchable()) {
      return '';
    }
    const count = this.shown().length;
    return count === 0 ? this.emptyText() : count === 1 ? '1 resultado' : `${count} resultados`;
  });

  protected optionId(index: number): string {
    return `${this.id}-option-${index}`;
  }

  protected toggle(): void {
    if (this.open()) {
      this.close(false);
    } else {
      this.openList(false, 'first');
    }
  }

  protected pick(option: SelectOption): void {
    this.value.set(option.value);
    this.close(true);
  }

  protected onSearch(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    // O primeiro resultado vira a opção ativa: digitar "pint" e Enter escolhe "Pintura".
    this.activeIndex.set(0);
    this.keyboardActive.set(true);
  }

  protected onKeydown(event: KeyboardEvent): void {
    const inSearch = event.target !== this.trigger().nativeElement;
    const count = this.shown().length;

    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp': {
        event.preventDefault();
        const step = event.key === 'ArrowDown' ? 1 : -1;
        if (!this.open()) {
          this.openList(true, step === 1 ? 'first' : 'last');
        } else if (count > 0) {
          this.moveTo((this.activeIndex() + step + count) % count);
        }
        break;
      }
      case 'Home':
      case 'End':
        // Na busca, Início e Fim levam o cursor ao começo e ao fim do texto.
        if (this.open() && !inSearch && count > 0) {
          event.preventDefault();
          this.moveTo(event.key === 'Home' ? 0 : count - 1);
        }
        break;
      case 'Enter':
      case ' ':
        // Na busca, o espaço é uma letra do texto.
        if (event.key === ' ' && inSearch) {
          break;
        }
        event.preventDefault();
        if (this.open()) {
          this.pickActive();
        } else {
          this.openList(false, 'first');
        }
        break;
      case 'Escape':
        if (this.open()) {
          event.preventDefault();
          event.stopPropagation();
          this.close(true);
        }
        break;
    }
  }

  protected keepFocus(event: MouseEvent): void {
    // Clicar numa opção, na rolagem ou no vazio do painel não pode tirar o foco do campo nem da busca.
    if (!(event.target as Element).closest('input')) {
      event.preventDefault();
    }
  }

  protected closeOnOutsideClick(event: Event): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) {
      this.close(false);
    }
  }

  protected closeOnFocusLeave(event: FocusEvent): void {
    const next = event.relatedTarget as Node | null;
    if (this.open() && next && !this.host.nativeElement.contains(next)) {
      this.close(false);
    }
  }

  private openList(byKeyboard: boolean, edge: 'first' | 'last'): void {
    const all = this.options();
    const chosen = all.findIndex((option) => option.value === this.value());
    this.query.set('');
    this.activeIndex.set(chosen >= 0 ? chosen : edge === 'first' ? 0 : Math.max(all.length - 1, 0));
    this.keyboardActive.set(byKeyboard);
    this.open.set(true);
    if (this.searchable()) {
      afterNextRender(() => this.searchBox()?.nativeElement.focus(), { injector: this.injector });
    }
    this.scrollToActive();
  }

  private close(returnFocus: boolean): void {
    if (!this.open()) {
      return;
    }
    this.open.set(false);
    this.query.set('');
    if (returnFocus) {
      this.trigger().nativeElement.focus();
    }
  }

  private pickActive(): void {
    const option = this.shown().at(this.activeIndex());
    if (option) {
      this.pick(option);
    }
  }

  private moveTo(index: number): void {
    this.keyboardActive.set(true);
    this.activeIndex.set(index);
    this.scrollToActive();
  }

  /** Mantém a opção ativa à vista quando a lista é mais alta do que o painel. */
  private scrollToActive(): void {
    afterNextRender(
      () => {
        // Partial: o jsdom dos testes não tem `scrollIntoView`.
        const row = this.rows().at(this.activeIndex())?.nativeElement as
          Partial<HTMLElement> | undefined;
        row?.scrollIntoView?.({ block: 'nearest' });
      },
      { injector: this.injector },
    );
  }
}
