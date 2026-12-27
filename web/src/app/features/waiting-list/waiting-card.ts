import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { AuthStore } from '../../core/auth/auth.store';
import { citiesInSentence } from '../../core/catalog/catalog-texts';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { Button } from '../../shared/ui/button/button';
import { Chip } from '../../shared/ui/chip/chip';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';

/** O que o cartão diz (`problem`) quando não deu para entrar na lista. */
export const JOIN_FAILED = 'Não deu para entrar na lista agora. Confira a conexão e tente de novo.';

/**
 * O que dizer a quem está em uma cidade que o Zelafy ainda não atende (textos aprovados em 2026-12-15): "Fora da área",
 * com o convite para a lista de espera, ou "Na lista". Vai na janela da Home e na página "Lista de espera".
 */
@Component({
  selector: 'zf-waiting-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Chip, Icon, Notice],
  host: { class: 'flex flex-col gap-4' },
  template: `
    <div class="flex items-start gap-3.5">
      <span
        class="flex size-11 flex-none items-center justify-center rounded-full"
        [class]="joined() ? 'bg-info text-on-info' : 'bg-surface-soft text-link'"
      >
        <zf-icon [name]="joined() ? 'check' : 'pin'" [size]="22" />
      </span>
      <div class="flex min-w-0 flex-col gap-1.5">
        @if (joined()) {
          <zf-chip tone="info">Na lista</zf-chip>
        } @else {
          <zf-chip tone="accent" class="bg-accent-soft!">Fora da área</zf-chip>
        }
        <h2 [id]="headingId()" class="m-0 text-lg leading-[1.3] tracking-[-0.02em]">
          {{ joined() ? 'Você está na lista de espera' : 'Ainda não atendemos ' + city() }}
        </h2>
        @if (joined()) {
          <p class="text-ink-muted m-0 text-sm leading-normal" role="status">
            Vamos avisar pelo
            @if (phone(); as number) {
              celular <span class="whitespace-nowrap">{{ number }}</span>
            } @else {
              seu celular
            }
            assim que o Zelafy chegar a {{ city() }}. Não precisa fazer mais nada.
          </p>
        } @else {
          <p class="text-ink-muted m-0 text-sm leading-normal">
            {{ start() }}Entre na lista de espera e avisamos você quando chegarmos à sua cidade.
          </p>
        }
      </div>
    </div>
    @if (problem(); as text) {
      <zf-notice kind="error">{{ text }}</zf-notice>
    }
    <div class="flex flex-col gap-2.5">
      @if (joined()) {
        <button
          type="button"
          zfButton="outline"
          class="h-[54px] rounded-[14px] text-base"
          (click)="left.emit()"
        >
          Voltar ao início
        </button>
      } @else {
        <button
          type="button"
          zfButton
          class="font-extrabold"
          [attr.aria-busy]="busy() ? 'true' : null"
          (click)="joining.emit()"
        >
          Entrar na lista de espera
        </button>
        <button
          type="button"
          zfButton="outline"
          class="h-[54px] rounded-[14px] text-base"
          (click)="changed.emit()"
        >
          Trocar o CEP
        </button>
      }
    </div>
  `,
})
export class WaitingCard {
  private readonly catalog = inject(CatalogStore);
  private readonly auth = inject(AuthStore);

  readonly city = input.required<string>();
  readonly joined = input.required<boolean>();
  /** O id do título, que dá nome à janela. */
  readonly headingId = input('waiting-title');
  readonly busy = input(false);
  readonly problem = input<string | null>(null);

  /** Pediu para entrar na lista. */
  readonly joining = output();
  /** Quer informar outro CEP. */
  readonly changed = output();
  /** Já está na lista e quer voltar ao início. */
  readonly left = output();

  protected readonly phone = computed(() => this.auth.user()?.maskedPhone ?? null);
  protected readonly start = computed(() => {
    const cities = this.catalog.cities();
    return cities.length === 0 ? '' : `Estamos começando por ${citiesInSentence(cities)}. `;
  });
}
