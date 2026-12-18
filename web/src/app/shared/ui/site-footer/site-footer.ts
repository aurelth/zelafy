import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * O rodapé. Na Home e nas telas de formulário é só o nome do Zelafy, e só na web (a partir de 768 px).
 * `links` troca pelo rodapé das páginas de apresentação ("Como funciona", "Para profissionais"), que vale
 * também no celular e traz os Termos de Uso, a Política de Privacidade e, se vier, o aviso `note`.
 */
@Component({
  selector: 'zf-site-footer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  host: { '[class]': 'links() ? "block" : "hidden md:block"' },
  template: `
    <footer class="border-line bg-surface border-t">
      <div class="mx-auto flex max-w-[1228px]" [class]="layout()">
        <span class="text-ink text-lg font-extrabold tracking-[-0.03em]">zelafy</span>
        @if (links()) {
          <nav aria-label="Documentos" class="flex flex-wrap gap-x-5 text-sm font-semibold">
            <a routerLink="/termos-de-uso" class="inline-flex min-h-11 items-center">
              Termos de Uso
            </a>
            <a routerLink="/politica-de-privacidade" class="inline-flex min-h-11 items-center">
              Política de Privacidade
            </a>
          </nav>
        }
        @if (note()) {
          <p class="text-ink-muted m-0 text-sm leading-normal">{{ note() }}</p>
        }
      </div>
    </footer>
  `,
})
export class SiteFooter {
  /** `<zf-site-footer links />`: o atributo sem valor também liga. */
  readonly links = input(false, { transform: booleanAttribute });

  /** Um aviso de uma linha à direita do rodapé (por exemplo, "Dados de exemplo…"). */
  readonly note = input('');

  protected readonly layout = computed(() =>
    this.links()
      ? 'flex-col gap-3 px-5 pt-6 pb-8 md:flex-row md:flex-wrap md:items-center md:justify-between md:gap-x-7 md:px-6 md:py-7'
      : 'px-6 py-7',
  );
}
