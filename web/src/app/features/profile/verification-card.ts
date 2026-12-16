import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Verification, VerificationStatus } from '../atender/professional-profile.models';
import { Button } from '../../shared/ui/button/button';
import { Icon, IconName } from '../../shared/ui/icon/icon';

interface View {
  /** O cartão: borda e fundo. */
  readonly card: string;
  /** A bolinha de 44 px com o ícone, à esquerda. */
  readonly tile: string;
  readonly tileIcon: IconName;
  readonly tileStroke: number;
  /** A etiqueta do estado, em cima do título. */
  readonly chip: string;
  readonly chipIcon: IconName;
  readonly chipIconSize: number;
  readonly chipStroke: number;
  readonly chipLabel: string;
  readonly title: string;
  readonly action: { readonly label: string; readonly link: string } | null;
}

const CARD = 'flex flex-col gap-4 rounded-[18px] p-4 md:p-5';
const TILE = 'flex size-11 flex-none items-center justify-center rounded-full';
const CHIP = 'inline-flex w-fit items-center whitespace-nowrap';
const SMALL_CHIP = `${CHIP} h-[26px] gap-1.5 rounded-[13px] px-2.5 text-xs font-bold`;

const SEND_DOCUMENTS = '/atender/documentos';

/**
 * Os quatro estados da verificação como o Perfil os mostra (desenhos aprovados em 2026-12-15 e, o "Falta enviar",
 * em 2026-12-16). Um cartão só, sem a etiqueta em maiúsculas do quadro (ela só rotulava cada estado no quadro).
 */
const VIEWS: Readonly<Record<VerificationStatus, View>> = {
  incomplete: {
    card: `${CARD} border-attention bg-attention-soft border-[1.5px]`,
    tile: `${TILE} bg-attention text-on-accent`,
    tileIcon: 'upload',
    tileStroke: 2.2,
    chip: `${CHIP} bg-attention text-on-accent h-[30px] gap-[7px] rounded-[15px] px-[13px] text-[13px] font-extrabold tracking-[0.01em]`,
    chipIcon: 'upload',
    chipIconSize: 16,
    chipStroke: 2.2,
    chipLabel: 'Falta enviar',
    title: 'Envie seus documentos para aparecer na busca',
    action: { label: 'Enviar documentos', link: SEND_DOCUMENTS },
  },
  'in-review': {
    card: `${CARD} border-line bg-surface border`,
    tile: `${TILE} bg-accent-soft text-on-accent`,
    tileIcon: 'clock',
    tileStroke: 1.9,
    chip: `${SMALL_CHIP} bg-accent-soft text-on-accent`,
    chipIcon: 'clock',
    chipIconSize: 14,
    chipStroke: 2,
    chipLabel: 'Em análise',
    title: 'Estamos conferindo seus documentos',
    action: null,
  },
  approved: {
    card: `${CARD} border-line bg-surface border`,
    tile: `${TILE} bg-verified text-on-verified`,
    tileIcon: 'check',
    tileStroke: 2.2,
    chip: `${SMALL_CHIP} bg-verified text-on-verified`,
    chipIcon: 'shield',
    chipIconSize: 14,
    chipStroke: 2,
    chipLabel: 'Documento verificado',
    title: 'Você foi aprovado',
    // Ainda não há painel do profissional: "Em breve" até a Etapa dos pedidos existir.
    action: { label: 'Ir para o painel', link: '/em-breve' },
  },
  'needs-adjustment': {
    card: `${CARD} border-danger bg-surface border-[1.5px]`,
    tile: `${TILE} bg-danger-soft text-danger`,
    tileIcon: 'alert',
    tileStroke: 1.9,
    chip: `${SMALL_CHIP} bg-danger-soft text-danger`,
    chipIcon: 'alert',
    chipIconSize: 14,
    chipStroke: 2,
    chipLabel: 'Precisa de ajuste',
    title: 'Não conseguimos aprovar ainda',
    action: { label: 'Enviar novamente', link: SEND_DOCUMENTS },
  },
};

const BODIES: Readonly<Record<Exclude<VerificationStatus, 'needs-adjustment'>, string>> = {
  incomplete:
    'Falta o último passo do seu cadastro. Depois que você enviar, a equipe do Zelafy confere cada documento antes de mostrar o seu perfil aos clientes.',
  'in-review':
    'A equipe do Zelafy confere cada documento antes de mostrar o seu perfil na busca. Avisamos assim que terminar.',
  approved:
    'Seu perfil já pode aparecer na busca e você pode receber pedidos de clientes perto de você.',
};

const ADJUSTMENT_WITHOUT_NOTE =
  'A equipe do Zelafy pediu um ajuste nos seus documentos. Envie as fotos de novo.';

/**
 * O cartão da verificação no Perfil do profissional: em que pé está e, quando cabe, o botão para o próximo passo.
 * O motivo do ajuste vem da equipe como texto puro e entra na tela como texto, nunca como HTML.
 */
@Component({
  selector: 'zf-verification-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
  host: { class: 'block' },
  template: `
    <section [class]="view().card" aria-labelledby="verification-title">
      <div class="flex items-start gap-3.5">
        <span [class]="view().tile">
          <zf-icon [name]="view().tileIcon" [size]="22" [strokeWidth]="view().tileStroke" />
        </span>
        <div class="flex min-w-0 flex-1 flex-col gap-1.5">
          <span [class]="view().chip">
            <zf-icon
              [name]="view().chipIcon"
              [size]="view().chipIconSize"
              [strokeWidth]="view().chipStroke"
            />
            {{ view().chipLabel }}
          </span>
          <h2
            id="verification-title"
            class="m-0 text-lg leading-[normal] font-extrabold tracking-[-0.02em]"
          >
            {{ view().title }}
          </h2>
          <p class="text-ink-muted m-0 text-sm leading-normal">{{ body() }}</p>
        </div>
      </div>
      @if (view().action; as action) {
        <a zfButton [routerLink]="action.link" class="h-[52px] rounded-[14px] font-extrabold">
          {{ action.label }}
        </a>
      }
    </section>
  `,
})
export class VerificationCard {
  readonly verification = input.required<Verification>();

  protected readonly view = computed(() => VIEWS[this.verification().status]);

  protected readonly body = computed(() => {
    const { status, note } = this.verification();
    if (status !== 'needs-adjustment') {
      return BODIES[status];
    }
    return note.trim() ? `Motivo: ${note.trim()}` : ADJUSTMENT_WITHOUT_NOTE;
  });
}
