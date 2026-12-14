import { ChangeDetectionStrategy, Component, output } from '@angular/core';

/** A classe dos passos (phone-step etc.): o elemento do passo ocupa a altura do cartão, senão a barra de ações não desce. */
export const STEP_HOST_CLASS = 'flex flex-1 flex-col md:flex-none';

/**
 * Um passo do formulário dentro do AuthShell: o conteúdo e, embaixo, as ações. No celular as ações ficam
 * numa barra fixa no pé da tela (com o respiro da área segura do aparelho); na web ficam logo abaixo do conteúdo.
 * O que tiver o atributo `zfActions` vai para a barra de ações.
 */
@Component({
  selector: 'zf-auth-step',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: STEP_HOST_CLASS },
  template: `
    <form class="flex flex-1 flex-col md:flex-none md:gap-5" novalidate (submit)="onSubmit($event)">
      <div class="flex flex-1 flex-col gap-[18px] px-5 pt-[18px] md:flex-none md:gap-5 md:p-0">
        <ng-content />
      </div>
      <div
        class="bg-page sticky bottom-0 mt-auto flex flex-col gap-1 px-5 pt-3 pb-[max(20px,env(safe-area-inset-bottom))] md:static md:gap-5 md:bg-transparent md:p-0"
      >
        <ng-content select="[zfActions]" />
      </div>
    </form>
  `,
})
export class AuthStep {
  /** O formulário foi enviado (Enter num campo ou o botão de ação). A página não recarrega. */
  readonly submitted = output();

  protected onSubmit(event: Event): void {
    event.preventDefault();
    this.submitted.emit();
  }
}
