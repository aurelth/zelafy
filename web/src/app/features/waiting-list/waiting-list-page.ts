import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AddressApi } from '../../core/address/address.api';
import { WaitingListPlace } from '../../core/address/address.models';
import { AuthStore } from '../../core/auth/auth.store';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { JOIN_FAILED, WaitingCard } from './waiting-card';

/**
 * "Lista de espera" de uma cidade (desenho aprovado em 2026-12-26). É para onde volta quem tocou em "Entrar na lista de
 * espera" na Home sem ter entrado: depois da tela de entrar, a pessoa continua daqui. Uma cidade que não existe, ou que o
 * Zelafy já atende, leva à Home.
 */
@Component({
  selector: 'zf-waiting-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, Notice, RouterLink, SiteFooter, SiteHeader, WaitingCard],
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[688px] flex-1 flex-col gap-5 px-5 pt-5 pb-6 md:px-6 md:pt-12 md:pb-16"
    >
      <div class="flex items-center gap-3">
        <a zfButton="square" routerLink="/" aria-label="Voltar ao início" class="md:hidden">
          <zf-icon name="chevron-left" />
        </a>
        <h1 class="m-0 text-[22px] leading-[1.15] md:text-4xl">Lista de espera</h1>
      </div>
      @if (place(); as at) {
        <section
          aria-labelledby="waiting-title"
          class="border-line bg-surface rounded-[18px] border p-5"
        >
          <zf-waiting-card
            [city]="at.city"
            [joined]="at.joined"
            [busy]="busy()"
            [problem]="problem()"
            (joining)="join(at)"
            (changed)="goHome()"
            (left)="goHome()"
          />
        </section>
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar a lista de espera agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </main>
    <zf-site-footer />
  `,
})
export class WaitingListPage implements OnInit {
  private readonly api = inject(AddressApi);
  private readonly auth = inject(AuthStore);
  private readonly catalog = inject(CatalogStore);
  private readonly router = inject(Router);

  /** O código do IBGE da cidade, do endereço da página. */
  private readonly ibge = inject(ActivatedRoute).snapshot.paramMap.get('ibge') ?? '';

  protected readonly place = signal<WaitingListPlace | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  ngOnInit(): void {
    void this.catalog.load();
    if (!this.auth.user()) {
      void this.auth.loadUser();
    }
    void this.load();
  }

  protected async load(): Promise<void> {
    if (!/^\d{7}$/.test(this.ibge)) {
      await this.goHome();
      return;
    }
    this.failed.set(false);
    try {
      const place = await this.api.waitingList(Number(this.ibge));
      if (place.served) {
        await this.goHome();
        return;
      }
      this.place.set(place);
    } catch (error: unknown) {
      if (toProblem(error).code === ProblemCodes.cityNotFound) {
        await this.goHome();
      } else {
        this.failed.set(true);
      }
    }
  }

  protected async join(place: WaitingListPlace): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set(null);
    try {
      this.place.set(await this.api.joinWaitingList(place.ibgeCode));
    } catch (error: unknown) {
      if (toProblem(error).code === ProblemCodes.waitingListCityOpen) {
        await this.goHome();
      } else {
        this.problem.set(JOIN_FAILED);
      }
    } finally {
      this.busy.set(false);
    }
  }

  protected goHome(): Promise<boolean> {
    return this.router.navigateByUrl('/', { replaceUrl: true });
  }
}
