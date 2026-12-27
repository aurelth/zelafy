import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Notice } from '../../../shared/ui/notice/notice';
import { Overlay } from '../../../shared/ui/overlay/overlay';
import { TextField } from '../../../shared/ui/text-field/text-field';
import { Municipality } from './admin-catalog.models';
import { CatalogDesk } from './catalog-desk';

/** Quanto a tela espera a pessoa parar de digitar antes de procurar. */
export const SEARCH_WAIT_MS = 250;
const MIN_TERM = 2;

/** A janela "Nova cidade" (desenho aprovado em 2026-12-26): procura na lista oficial do IBGE e põe a cidade na lista, desligada. */
@Component({
  selector: 'zf-city-window',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Notice, Overlay, TextField],
  host: { class: 'contents' },
  template: `
    <zf-overlay labelledBy="city-title" (dismissed)="close()">
      <h2 id="city-title" class="m-0 text-[22px] leading-[1.2] tracking-[-0.02em]">Nova cidade</h2>
      <zf-text-field
        label="Procure a cidade"
        placeholder="Digite o nome"
        autocomplete="off"
        describedBy="city-status"
        [autofocus]="true"
        [value]="term()"
        (valueChange)="search($event)"
      />
      @if (found().length > 0) {
        <ul class="m-0 flex list-none flex-col gap-1 p-0">
          @for (city of found(); track city.ibgeCode) {
            <li>
              <button
                type="button"
                class="bg-surface-soft flex min-h-[52px] w-full cursor-pointer items-center justify-between gap-3 rounded-xl px-3.5 text-left text-[15px] font-bold"
                (click)="add(city)"
              >
                {{ city.name }}, {{ city.state }}
                <span class="text-link">Adicionar</span>
              </button>
            </li>
          }
        </ul>
      }
      <p id="city-status" role="status" class="text-ink-muted m-0 text-sm empty:hidden">
        {{ status() }}
      </p>
      @if (problem(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
      <p class="text-ink-muted m-0 text-sm leading-[1.45]">
        A lista é a oficial do IBGE, para o CEP do cliente cair na cidade certa. A cidade entra
        desligada; ligue quando houver profissionais.
      </p>
      <button
        type="button"
        zfButton="outline"
        class="h-[54px] flex-none rounded-[14px] text-base"
        (click)="close()"
      >
        Fechar
      </button>
    </zf-overlay>
  `,
})
export class CityWindow {
  private readonly desk = inject(CatalogDesk);
  private timer: ReturnType<typeof setTimeout> | undefined;
  private seq = 0;

  protected readonly term = signal('');
  protected readonly found = signal<readonly Municipality[]>([]);
  protected readonly status = signal('');
  protected readonly problem = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
    });
  }

  protected search(term: string): void {
    this.term.set(term);
    this.problem.set(null);
    clearTimeout(this.timer);
    const seq = ++this.seq;
    if (term.trim().length < MIN_TERM) {
      this.found.set([]);
      this.status.set('');
      return;
    }
    this.timer = setTimeout(() => void this.ask(term.trim(), seq), SEARCH_WAIT_MS);
  }

  /** Só a resposta da última busca vale: uma mais lenta, de antes, é deixada de lado. */
  private async ask(term: string, seq: number): Promise<void> {
    try {
      const found = await this.desk.searchCity(term);
      if (seq === this.seq) {
        this.found.set(found);
        this.status.set(
          found.length === 0 ? 'Nenhuma cidade fora da sua lista tem esse nome.' : '',
        );
      }
    } catch {
      if (seq === this.seq) {
        this.found.set([]);
        this.problem.set('Não deu para procurar agora. Confira a conexão e tente de novo.');
      }
    }
  }

  protected async add(city: Municipality): Promise<void> {
    this.problem.set(await this.desk.addCity(city));
  }

  protected close(): void {
    this.desk.searchingCity.set(false);
  }
}
