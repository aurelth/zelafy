import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon, IconName } from '../icon/icon';

/**
 * - soft: a etiqueta neutra das ilustrações ("3 fotos", "Qui · 9h · Visita");
 * - accent: a etiqueta amarela ("Pagamento protegido");
 * - badge: a etiqueta amarela maior do topo de uma página ("Como funciona").
 *
 * As outras têm o tamanho da amarela, e a cor diz sempre a mesma coisa (aprovado em 2026-12-28):
 * - info: azul, é a vez de quem lê ("3 propostas", "Falta pagar"), e o papel "Cliente";
 * - waiting: amarelo, espera a outra pessoa ("Aguardando propostas");
 * - verified: verde, combinado ou conferido ("Contratado", "Documento verificado");
 * - danger: vermelho, cancelado;
 * - neutral: cinza, acabou sem acontecer ("A data passou").
 */
export type ChipTone =
  'soft' | 'accent' | 'badge' | 'info' | 'waiting' | 'verified' | 'danger' | 'neutral';

const SMALL = 'h-[26px] rounded-[13px] px-2.5 text-xs';

const TONES: Record<ChipTone, string> = {
  soft: 'bg-chip text-on-chip h-8 rounded-2xl px-3 text-[13px]',
  accent: `bg-accent text-on-accent ${SMALL}`,
  badge: 'bg-accent text-on-accent h-[30px] rounded-[15px] px-3.5 text-[13px]',
  info: `bg-info text-on-info ${SMALL}`,
  waiting: `bg-waiting text-on-waiting ${SMALL}`,
  verified: `bg-verified text-on-verified ${SMALL}`,
  danger: `bg-danger-soft text-danger ${SMALL}`,
  neutral: `bg-chip text-on-chip ${SMALL}`,
};

/** Uma etiqueta pequena de uma linha só, em forma de pílula. Não é clicável: é só texto de apoio. */
@Component({
  selector: 'zf-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: { '[class]': 'classes()' },
  template: `
    @if (icon(); as name) {
      <zf-icon [name]="name" [size]="14" [strokeWidth]="2.2" />
    }
    <ng-content />
  `,
})
export class Chip {
  readonly tone = input<ChipTone>('soft');
  /** Nas etiquetas de estado, para a cor não ser o único sinal. */
  readonly icon = input<IconName | null>(null);

  protected readonly classes = computed(
    () =>
      `inline-flex items-center gap-1.5 self-start font-bold whitespace-nowrap ${TONES[this.tone()]}`,
  );
}

/** Como um estado aparece: a cor, o ícone e o texto. */
export interface StatusLook {
  readonly tone: ChipTone;
  readonly icon: IconName;
  readonly text: string;
}
