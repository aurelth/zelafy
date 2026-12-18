import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { Icon } from '../icon/icon';
import { Notice } from '../notice/notice';

let nextId = 0;

/**
 * A caixa "Li e aceito" do cadastro (desenho aprovado em 2026-12-18): um cartão com a caixa de marcar, o texto
 * (de quem usa: a frase e os links) e, embaixo, uma frase de apoio. A caixa de marcar é de verdade, escondida
 * atrás do desenho, com 44 px de toque: o leitor de tela anuncia "marcado" e a barra de espaço funciona.
 * Clicar no texto também marca; clicar num link do texto só abre o link. Não desabilita nada: se a pessoa tentar
 * continuar sem marcar, quem usa passa `problem` e o cartão fica vermelho, com o motivo escrito embaixo.
 */
@Component({
  selector: 'zf-consent-check',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, Notice],
  host: { class: 'flex flex-col gap-2' },
  template: `
    <div
      class="bg-surface flex items-start gap-2.5 rounded-2xl py-2.5 pr-4 pb-3 pl-1.5 has-[:focus-visible]:outline-3 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-(--zf-link)"
      [class]="cardClasses()"
    >
      <span class="relative flex size-11 flex-none items-center justify-center">
        <input
          type="checkbox"
          class="absolute inset-0 m-0 size-full cursor-pointer opacity-0"
          [id]="id"
          [checked]="checked()"
          [attr.aria-invalid]="problem() ? 'true' : null"
          [attr.aria-describedby]="describedBy()"
          (change)="onChange($event)"
        />
        <span
          aria-hidden="true"
          class="box-border flex size-6 items-center justify-center rounded-[7px] border-2"
          [class]="boxClasses()"
        >
          @if (checked()) {
            <zf-icon name="check" [size]="14" [strokeWidth]="3" />
          }
        </span>
      </span>
      <div class="min-w-0 pt-2.5 text-sm leading-normal">
        <label [for]="id" class="[&_a]:underline"><ng-content /></label>
        <span [id]="noteId" class="text-ink-muted mt-1 block text-xs leading-[1.4]">
          {{ note() }}
        </span>
      </div>
    </div>
    @if (problem(); as text) {
      <zf-notice [id]="problemId" kind="error">{{ text }}</zf-notice>
    }
  `,
})
export class ConsentCheck {
  private readonly uid = nextId++;
  protected readonly id = `zf-consent-${this.uid}`;
  protected readonly noteId = `${this.id}-note`;
  protected readonly problemId = `${this.id}-problem`;

  readonly checked = model(false);

  /** A frase de apoio embaixo do texto (o que fica guardado quando a pessoa aceita). */
  readonly note = input.required<string>();

  /** O motivo, quando a pessoa tentou continuar sem marcar; nulo quando está tudo certo. */
  readonly problem = input<string | null>(null);

  protected readonly describedBy = computed(() =>
    this.problem() === null ? this.noteId : `${this.noteId} ${this.problemId}`,
  );

  protected readonly cardClasses = computed(() =>
    this.problem() === null ? 'border-[1.5px] border-field-line' : 'border-2 border-danger',
  );

  protected readonly boxClasses = computed(() => {
    if (this.checked()) {
      return 'border-link bg-link text-(--zf-on-link)';
    }
    return this.problem() === null ? 'border-field-line bg-surface' : 'border-danger bg-surface';
  });

  protected onChange(event: Event): void {
    this.checked.set((event.target as HTMLInputElement).checked);
  }
}
