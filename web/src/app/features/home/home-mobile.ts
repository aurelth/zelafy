import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Logo } from '../../shared/ui/logo/logo';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';
import { AVATAR_TONES, PROFESSIONALS, SERVICES } from './home-content';

/**
 * O miolo da Home no celular (abaixo de 768 px): topo com logo, tema e o sino (quem entrou) ou "Entrar" (quem
 * não entrou), a busca, os seis serviços, o cartão de pagamento protegido e dois profissionais de exemplo.
 * Os destinos ainda não construídos (serviços, busca, sino, "Ver todos") levam a "Em breve".
 */
@Component({
  selector: 'zf-home-mobile',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Logo, RouterLink, ThemeToggle],
  host: { class: 'flex flex-col gap-[18px] px-5 pt-5 md:hidden' },
  template: `
    <div class="flex items-center justify-between">
      <zf-logo style="--zf-logo-ring: var(--zf-page)" />
      <div class="flex items-center gap-2">
        <zf-theme-toggle />
        @if (auth.status() === 'authenticated') {
          <a zfButton="square" routerLink="/em-breve" aria-label="Notificações">
            <zf-icon name="bell" [strokeWidth]="1.8" />
          </a>
        } @else if (auth.status() === 'anonymous') {
          <a zfButton="compact" routerLink="/entrar" class="h-11 rounded-[14px] px-[18px]">
            Entrar
          </a>
        }
      </div>
    </div>

    <div class="flex flex-col gap-1.5">
      <h1 class="m-0 text-[27px] leading-[1.15]">Seu serviço em boas mãos.</h1>
      <p class="text-ink-muted m-0 text-sm leading-[1.4]">
        Compare orçamentos de profissionais verificados perto de você.
      </p>
    </div>

    <form role="search" class="relative" (submit)="comingSoon($event)">
      <zf-icon
        name="search"
        class="text-ink-muted pointer-events-none absolute top-4 left-4"
        [strokeWidth]="1.8"
      />
      <input
        type="search"
        aria-label="Buscar serviço"
        placeholder="Ex.: trocar chuveiro, pintar sala"
        class="border-line bg-surface text-ink placeholder:text-ink-muted box-border h-[52px] w-full rounded-[14px] border pr-4 pl-[46px] text-[15px]"
      />
    </form>

    <div class="grid grid-cols-3 gap-2.5">
      @for (service of services; track service.name) {
        <a
          routerLink="/em-breve"
          class="border-line bg-surface flex min-h-11 flex-col items-center gap-2 rounded-[18px] border px-0.5 py-3.5"
        >
          <span
            class="bg-surface-soft text-link flex size-12 items-center justify-center rounded-[15px]"
          >
            <zf-icon [name]="service.icon" [size]="24" [strokeWidth]="1.8" />
          </span>
          <span class="text-center text-xs leading-[1.2] font-bold">{{ service.name }}</span>
        </a>
      }
    </div>

    <div class="bg-brand text-on-brand flex items-start gap-3 rounded-[18px] p-4">
      <zf-icon name="shield-check" class="text-accent mt-0.5" [size]="26" />
      <div class="flex flex-col gap-1">
        <span class="text-[15px] font-bold">Pagamento protegido</span>
        <span class="text-[13px] leading-[1.4]">
          O valor só é liberado ao profissional depois que você confirma o serviço.
        </span>
      </div>
    </div>

    <section class="flex flex-col gap-2.5">
      <div class="flex items-baseline justify-between">
        <h2 class="m-0 text-base font-bold tracking-normal">Verificados perto de você</h2>
        <a routerLink="/em-breve" class="text-link text-[13px] font-bold">Ver todos</a>
      </div>
      @for (pro of professionals; track pro.name) {
        <div class="border-line bg-surface flex items-center gap-3 rounded-2xl border p-3">
          <div
            class="flex size-12 flex-none items-center justify-center rounded-full text-base font-bold"
            [class]="tones[pro.tone]"
          >
            {{ pro.initials }}
          </div>
          <div class="flex min-w-0 flex-1 flex-col gap-0.5">
            <span class="text-[15px] font-bold">{{ pro.name }}</span>
            <span class="text-ink-muted text-[13px]">{{ pro.area }} · {{ pro.distance }}</span>
            <span class="text-ink-muted text-xs">
              <b class="text-ink">{{ pro.rating }}</b> · Documento verificado
            </span>
          </div>
          <div class="flex flex-none flex-col text-right">
            <span class="text-ink-muted text-[11px]">a partir de</span>
            <span class="text-base font-extrabold">{{ pro.from }}</span>
          </div>
        </div>
      }
    </section>
  `,
})
export class HomeMobile {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly services = SERVICES;
  protected readonly professionals = PROFESSIONALS.slice(0, 2);
  protected readonly tones = AVATAR_TONES;

  /** A busca ainda não existe: enviar leva a "Em breve" e não guarda o que foi digitado. */
  protected comingSoon(event: Event): void {
    event.preventDefault();
    void this.router.navigateByUrl('/em-breve');
  }
}
