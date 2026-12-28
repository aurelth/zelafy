import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * - soft: a etiqueta neutra das ilustrações ("3 fotos", "Qui · 9h · Visita");
 * - accent: a etiqueta amarela ("Pagamento protegido");
 * - badge: a etiqueta amarela maior do topo de uma página ("Como funciona");
 * - info: a etiqueta azul clara, com o tamanho da amarela (o papel "Cliente");
 * - neutral: a etiqueta cinza, do mesmo tamanho (um pedido "Cancelado");
 * - attention: a etiqueta amarela clara, do mesmo tamanho (uma proposta cuja data passou);
 * - verified: a etiqueta verde do selo ("Profissional verificado").
 */
export type ChipTone = 'soft' | 'accent' | 'badge' | 'info' | 'neutral' | 'attention' | 'verified';

const TONES: Record<ChipTone, string> = {
  soft: 'bg-chip text-on-chip h-8 rounded-2xl px-3 text-[13px]',
  accent: 'bg-accent text-on-accent h-[26px] rounded-[13px] px-2.5 text-xs',
  badge: 'bg-accent text-on-accent h-[30px] rounded-[15px] px-3.5 text-[13px]',
  info: 'bg-info text-on-info h-[26px] rounded-[13px] px-2.5 text-xs',
  neutral: 'bg-chip text-on-chip h-[26px] rounded-[13px] px-2.5 text-xs',
  attention: 'bg-accent-soft text-on-accent h-[26px] rounded-[13px] px-2.5 text-xs',
  verified: 'bg-verified text-on-verified h-[26px] rounded-[13px] px-2.5 text-xs',
};

/** Uma etiqueta pequena de uma linha só, em forma de pílula. Não é clicável: é só texto de apoio. */
@Component({
  selector: 'zf-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
  template: '<ng-content />',
})
export class Chip {
  readonly tone = input<ChipTone>('soft');

  protected readonly classes = computed(
    () => `inline-flex items-center self-start font-bold whitespace-nowrap ${TONES[this.tone()]}`,
  );
}
