import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** A área de toque dos links do texto legal chega a 44 px sem mexer no visual (o texto tem 12 a 14 px). */
const LEGAL_LINK =
  "text-link relative font-bold before:absolute before:-inset-x-1 before:-inset-y-3.5 before:content-['']";

/**
 * "Termos de Uso e a Política de Privacidade", os dois links que fecham as frases de aceite ("Ao continuar, você
 * aceita os …", "Li e aceito os …"). Abrem em outra aba, para a pessoa não perder o que já digitou. O texto de
 * antes e o ponto final são de quem usa.
 */
@Component({
  selector: 'zf-legal-links',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  host: { class: 'contents' },
  template: `<a [class]="link" routerLink="/termos-de-uso" target="_blank" rel="noopener"
      >Termos de Uso</a
    >
    e a
    <a [class]="link" routerLink="/politica-de-privacidade" target="_blank" rel="noopener"
      >Política de Privacidade</a
    >`,
})
export class LegalLinks {
  protected readonly link = LEGAL_LINK;
}
