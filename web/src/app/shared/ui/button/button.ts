import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * - primary: o botão grande de ação da tela (54 px, índigo);
 * - outline: botão de contorno do cabeçalho (44 px);
 * - back: contorno pequeno com seta, "Alterar número" na web;
 * - square: o quadrado de 44 px só com ícone (voltar, no celular);
 * - compact: o botão cheio, menor que o primário (46 px, índigo): "Criar conta" do cabeçalho, "Entrar" no
 *   celular e "Pedir orçamentos" da Home;
 * - link: texto de link com área de toque de 44 px.
 */
export type ButtonVariant = 'primary' | 'outline' | 'back' | 'square' | 'compact' | 'link';

/**
 * O visual dos botões e links de ação, em cima do elemento nativo (`<button zfButton>` ou `<a zfButton>`),
 * para o teclado, o foco e o leitor de tela continuarem sendo os do navegador.
 */
@Component({
  // eslint-disable-next-line @angular-eslint/component-selector -- seletor de atributo em elemento nativo: o botão continua sendo um <button> ou um <a>
  selector: 'button[zfButton], a[zfButton]',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[attr.data-variant]': 'resolved()' },
  styleUrl: './button.scss',
  template: '<ng-content />',
})
export class Button {
  /** `<button zfButton>` é o botão principal; `zfButton="outline"` escolhe outro. */
  readonly variant = input<ButtonVariant | ''>('', { alias: 'zfButton' });

  protected readonly resolved = computed<ButtonVariant>(() => this.variant() || 'primary');
}
