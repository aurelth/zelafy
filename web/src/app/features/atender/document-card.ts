import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { formatFileSize } from '../../shared/util/file-size';
import { DOCUMENT_TYPES_ACCEPTED } from './atender-catalog';
import { VerificationDocument } from './professional-profile.models';

/** O que o cartão está fazendo com a foto agora: mandando para a API ou tirando de lá. */
export type DocumentBusy = 'uploading' | 'removing';

/**
 * O cartão de um documento do passo 2 (desenho aprovado em 2026-12-15): o título e a dica, e logo abaixo ou a
 * zona de envio (clicar, arrastar ou, no celular, tirar a foto) ou a foto já enviada, com o "x" de remover. Não
 * fala com a API: avisa a tela com `picked` (o arquivo escolhido) e `removed`, e a tela devolve o que mostrar.
 */
@Component({
  selector: 'zf-document-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Notice],
  styleUrl: './document-card.scss',
  host: { class: 'block' },
  template: `
    <section
      class="border-line bg-surface flex flex-col gap-3 rounded-[18px] border p-4"
      [attr.aria-labelledby]="titleId()"
    >
      <div class="flex flex-col gap-0.5">
        <h2 [id]="titleId()" class="m-0 text-base leading-[normal] font-extrabold tracking-normal">
          {{ title() }}
        </h2>
        <p class="text-ink-muted m-0 text-[13px] leading-[1.4]">{{ hint() }}</p>
      </div>

      @if (document(); as sent) {
        <div class="row" [attr.aria-busy]="busy() === 'removing' || null">
          <span
            class="border-line bg-surface-soft text-link flex size-[50px] flex-none items-center justify-center rounded-xl border"
          >
            <zf-icon name="image" [size]="22" />
          </span>
          <span class="flex min-w-0 flex-1 flex-col gap-1">
            <span class="overflow-hidden text-sm font-bold text-ellipsis whitespace-nowrap">
              {{ sent.fileName }}
            </span>
            <span class="text-ink-muted text-[13px] leading-[normal] font-medium">
              {{ formatSize(sent.sizeBytes) }} · enviada
            </span>
          </span>
          <button
            type="button"
            class="remove"
            [attr.aria-label]="'Remover: ' + title()"
            [disabled]="busy() !== null"
            (click)="removed.emit()"
          >
            <zf-icon name="x" [strokeWidth]="2.2" />
          </button>
        </div>
      } @else {
        <label
          class="zone"
          [class.dragging]="dragging()"
          [attr.aria-busy]="busy() === 'uploading' || null"
          (dragenter)="dragOver($event)"
          (dragover)="dragOver($event)"
          (dragleave)="dragLeave($event)"
          (drop)="dropped($event)"
        >
          <input
            class="file"
            type="file"
            [accept]="accepted"
            [attr.aria-label]="'Escolher arquivo: ' + title()"
            [disabled]="busy() !== null"
            (change)="chosen($event)"
          />
          <span
            class="bg-surface-soft text-link flex size-11 items-center justify-center rounded-full"
          >
            <zf-icon name="upload" [size]="22" [strokeWidth]="2" />
          </span>
          @if (busy() === 'uploading') {
            <span role="status" class="text-[15px] leading-[normal] font-extrabold">
              Enviando a foto…
            </span>
          } @else {
            <span class="text-[15px] leading-[normal] font-extrabold">
              <span class="md:hidden">Toque para adicionar</span>
              <span class="hidden md:inline">Clique ou arraste o arquivo para cá</span>
            </span>
            <span class="pick">
              <span class="md:hidden">Tirar foto ou escolher</span>
              <span class="hidden md:inline">Escolher arquivo</span>
            </span>
          }
          <span class="text-ink-muted text-xs leading-[normal] font-semibold">
            JPG ou PNG · até 10 MB
          </span>
        </label>
      }

      @if (problem(); as text) {
        <zf-notice kind="error">{{ text }}</zf-notice>
      }
    </section>
  `,
})
export class DocumentCard {
  /** O código do documento ("id-front"): só serve para dar um `id` próprio ao título. */
  readonly code = input.required<string>();
  readonly title = input.required<string>();
  readonly hint = input.required<string>();
  /** A foto já enviada, se houver. */
  readonly document = input<VerificationDocument | null>(null);
  readonly busy = input<DocumentBusy | null>(null);
  /** O que deu errado com este documento, em texto de tela. */
  readonly problem = input<string | null>(null);

  /** A pessoa escolheu (ou soltou) um arquivo. A tela confere e manda para a API. */
  readonly picked = output<File>();
  readonly removed = output();

  protected readonly accepted = DOCUMENT_TYPES_ACCEPTED.join(',');
  protected readonly dragging = signal(false);
  protected readonly titleId = computed(() => `document-${this.code()}-title`);
  protected readonly formatSize = formatFileSize;

  protected chosen(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0);
    // Limpa a escolha para a mesma foto poder ser escolhida de novo depois de recusada ou removida.
    input.value = '';
    if (file) {
      this.picked.emit(file);
    }
  }

  protected dragOver(event: DragEvent): void {
    event.preventDefault();
    if (this.busy() === null) {
      this.dragging.set(true);
    }
  }

  protected dragLeave(event: DragEvent): void {
    // Passar por cima de um filho da zona também dispara "dragleave": só apaga quando sai da zona de fato.
    const zone = event.currentTarget as Node;
    if (!(event.relatedTarget instanceof Node) || !zone.contains(event.relatedTarget)) {
      this.dragging.set(false);
    }
  }

  protected dropped(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    const file = event.dataTransfer?.files.item(0);
    if (file && this.busy() === null) {
      this.picked.emit(file);
    }
  }
}
