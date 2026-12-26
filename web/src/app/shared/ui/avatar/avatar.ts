import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { AuthStore } from '../../../core/auth/auth.store';
import { OwnPhoto } from '../../../core/auth/own-photo';
import { initials } from '../../util/person';
import { Icon } from '../icon/icon';

/**
 * O círculo de uma pessoa: a foto de perfil ou, sem ela, as iniciais do nome (ou o ícone de pessoa, sem nome). O
 * tamanho, a cor e a letra são de quem usa. O nome vem sempre escrito ao lado: o leitor de tela pula o círculo.
 */
@Component({
  selector: 'zf-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  host: {
    'aria-hidden': 'true',
    class: 'flex flex-none items-center justify-center overflow-hidden rounded-full font-bold',
  },
  template: `
    @if (photo(); as url) {
      <img [src]="url" alt="" draggable="false" class="size-full object-cover" />
    } @else if (letters()) {
      {{ letters() }}
    } @else {
      <zf-icon name="user" [size]="iconSize()" [strokeWidth]="1.8" />
    }
  `,
})
export class Avatar {
  readonly photo = input<string | null>(null);
  readonly name = input<string | null | undefined>(null);
  /** O que mostrar no lugar das iniciais quando não há nome ("AD" no painel); vazio mostra o ícone. */
  readonly fallback = input('');
  readonly iconSize = input(18);

  protected readonly letters = computed(() => initials(this.name()) || this.fallback());
}

/** O círculo de quem entrou, com a própria foto. */
@Component({
  selector: 'zf-own-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar],
  host: { class: 'bg-surface-soft text-ink block flex-none rounded-full' },
  template: `
    <zf-avatar
      class="size-full"
      [photo]="own.url()"
      [name]="auth.user()?.name"
      [fallback]="fallback()"
      [iconSize]="iconSize()"
    />
  `,
})
export class OwnAvatar {
  readonly fallback = input('');
  readonly iconSize = input(18);

  protected readonly auth = inject(AuthStore);
  protected readonly own = inject(OwnPhoto);
}
