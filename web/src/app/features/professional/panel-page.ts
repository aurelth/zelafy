import { ChangeDetectionStrategy, Component, computed, effect, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { citiesInSentence } from '../../core/catalog/catalog-texts';
import { CatalogStore } from '../../core/catalog/catalog.store';
import { OwnAvatar } from '../../shared/ui/avatar/avatar';
import { Button } from '../../shared/ui/button/button';
import { Icon, IconName } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { ThemeToggle } from '../../shared/ui/theme-toggle/theme-toggle';
import { formatMoney } from '../../shared/util/money';
import { firstName } from '../../shared/util/person';
import { timeAgo } from '../../shared/util/time-ago';
import { VerificationStatus } from '../atender/professional-profile.models';
import { VerifiedSeal } from '../orders/offer-parts';
import { offeredDay } from '../orders/offer-texts';
import { placeText, scheduleText, serviceText } from '../orders/order-texts';
import { InfoCard } from './info-card';
import { OpenOrder } from './open-order.models';
import { PanelStore } from './panel.store';
import { ProfessionalShell } from './professional-shell';
import { ProposalStatusChip } from './proposal-status-chip';

/** O que a página de um pedido deixa na navegação ao voltar depois de retirar a proposta. */
export const WITHDRAWN_STATE = { withdrawn: true } as const;

/** O endereço das propostas enviadas: a mesma página, com a outra lista. */
export const SENT_TAB = { aba: 'enviadas' } as const;

interface Waiting {
  readonly icon: IconName;
  readonly title: string;
  readonly text: string;
  readonly action: string;
  readonly link: string;
}

const DOCUMENTS = '/atender/documentos';
const WAITING: Readonly<Record<Exclude<VerificationStatus, 'approved'>, Waiting>> = {
  incomplete: {
    icon: 'upload',
    title: 'Falta enviar os seus documentos',
    text: 'Os pedidos aparecem depois da verificação. Envie os quatro documentos para a nossa equipe conferir.',
    action: 'Enviar documentos',
    link: DOCUMENTS,
  },
  'in-review': {
    icon: 'shield',
    title: 'Os pedidos aparecem depois da verificação',
    text: 'Estamos conferindo os seus documentos. Assim que o cadastro for aprovado, avisamos você por SMS e os pedidos das suas cidades aparecem aqui.',
    action: 'Ver a minha verificação',
    link: '/perfil',
  },
  'needs-adjustment': {
    icon: 'alert',
    title: 'Precisamos de um ajuste nos seus documentos',
    text: 'Os pedidos aparecem depois da verificação. Veja o motivo e envie as fotos de novo.',
    action: 'Ver o que falta',
    link: DOCUMENTS,
  },
};

/**
 * O painel do profissional (desenho aprovado em 2026-12-28): os pedidos novos dos serviços e das cidades dele e as propostas
 * que enviou. Os dois números do alto trocam a lista. Quem ainda não foi aprovado vê em que pé está a verificação; quem nem
 * disse o que faz vai ao "Atender".
 */
@Component({
  selector: 'zf-panel-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    Icon,
    InfoCard,
    Notice,
    OwnAvatar,
    ProfessionalShell,
    ProposalStatusChip,
    RouterLink,
    ThemeToggle,
    VerifiedSeal,
  ],
  template: `
    <zf-professional-shell>
      <div class="flex items-center justify-between gap-3">
        <div class="flex min-w-0 flex-col gap-0.5">
          <span class="text-ink-muted text-sm">Painel do profissional</span>
          <h1 class="m-0 text-[25px] leading-[1.2] break-words md:text-[32px]">{{ hello() }}</h1>
        </div>
        <div class="flex flex-none items-center gap-2.5">
          @if (panel.phase() === 'ready') {
            <zf-verified-seal class="max-md:hidden" />
          }
          <zf-theme-toggle />
          <zf-own-avatar class="size-[46px] text-[15px]" />
        </div>
      </div>
      @switch (panel.phase()) {
        @case ('ready') {
          <nav aria-label="Listas do painel" class="grid grid-cols-2 gap-2.5 md:gap-4">
            @for (tab of tabs(); track tab.label) {
              <a
                routerLink="/painel"
                [queryParams]="tab.params"
                class="bg-surface text-ink flex min-w-0 flex-col gap-1 rounded-[18px] p-3.5 md:p-[18px]"
                [class]="tab.open ? 'ring-link ring-2' : 'ring-line ring-1'"
                [attr.aria-current]="tab.open ? 'page' : null"
              >
                <span
                  class="text-2xl leading-[1.2] font-extrabold tracking-[-0.03em] md:text-[30px]"
                  >{{ tab.count }}</span
                >
                <span class="text-ink-muted text-sm">{{ tab.label }}</span>
              </a>
            }
          </nav>
          <p
            class="bg-accent-soft text-on-accent m-0 flex items-start gap-3 rounded-2xl px-[18px] py-3.5 text-sm leading-[1.45] font-semibold md:text-[15px]"
          >
            <zf-icon name="check" [size]="22" />
            Você não paga para ver pedidos nem para enviar propostas. A comissão só é cobrada quando
            o serviço é concluído.
          </p>
          @if (withdrawn) {
            <p
              role="status"
              class="bg-info text-on-info m-0 rounded-xl px-3.5 py-3 text-sm font-semibold"
            >
              Proposta retirada.
            </p>
          }
          @if (showsSent()) {
            <h2 [class]="heading">Propostas enviadas</h2>
            @for (row of panel.sent(); track row.proposal.id) {
              <a
                [routerLink]="['/painel/pedidos', row.orderId]"
                class="border-line bg-surface text-ink flex items-center gap-3.5 rounded-[18px] border p-[18px]"
              >
                <span class="flex min-w-0 flex-1 flex-col gap-1.5">
                  <zf-proposal-status-chip [status]="row.proposal.status" />
                  <span
                    class="text-[17px] leading-[1.3] font-extrabold tracking-[-0.02em] break-words"
                    >{{ service(row.service) }}</span
                  >
                  <span class="text-ink-muted text-sm leading-[1.45]"
                    >{{ place(row) }}<br />{{ day(row.proposal) }}</span
                  >
                </span>
                <span class="text-lg font-extrabold tracking-[-0.02em] whitespace-nowrap">{{
                  money(row.proposal.priceCents)
                }}</span>
              </a>
            } @empty {
              <zf-info-card icon="orders" title="Nenhuma proposta enviada">
                As propostas que você enviar aparecem aqui, até você retirar.
              </zf-info-card>
            }
          } @else {
            <h2 [class]="heading">Pedidos novos nas suas cidades</h2>
            @for (order of panel.orders(); track order.id) {
              <article
                class="border-line bg-surface flex flex-col gap-3.5 rounded-[18px] border p-4 md:flex-row md:items-center md:p-[18px]"
              >
                <div class="flex min-w-0 flex-1 items-start gap-3 md:items-center md:gap-3.5">
                  <span
                    class="bg-surface-soft text-link flex size-11 flex-none items-center justify-center rounded-xl"
                  >
                    <zf-icon [name]="order.service.icon" [size]="22" />
                  </span>
                  <div class="flex min-w-0 flex-col gap-1">
                    <h3
                      class="m-0 text-[17px] leading-[1.3] font-extrabold tracking-[-0.02em] break-words"
                    >
                      {{ service(order.service) }}
                    </h3>
                    <span class="text-ink-muted text-sm leading-[1.45]">{{ place(order) }}</span>
                    <span class="text-sm leading-[1.45] font-semibold">{{
                      schedule(order.schedule)
                    }}</span>
                    <span class="text-ink-muted text-[13px]">{{ about(order) }}</span>
                  </div>
                </div>
                <a
                  zfButton
                  class="h-[50px] flex-none rounded-xl text-[15px] font-extrabold md:h-[46px] md:w-auto md:px-[22px]"
                  [routerLink]="['/painel/pedidos', order.id]"
                  [attr.aria-label]="'Orçar ' + service(order.service)"
                  >Orçar</a
                >
              </article>
            } @empty {
              <zf-info-card icon="clock" title="Nenhum pedido novo agora">
                Quando alguém pedir um dos seus serviços em {{ cities() }}, o pedido aparece aqui e
                avisamos você por SMS.
                <a action zfButton="outline" routerLink="/atender" [class]="cardAction"
                  >Mudar serviços e cidades</a
                >
              </zf-info-card>
            }
          }
        }
        @case ('waiting') {
          @if (waiting(); as view) {
            <zf-info-card [icon]="view.icon" [title]="view.title">
              {{ view.text }}
              <a action zfButton="outline" [routerLink]="view.link" [class]="cardAction">{{
                view.action
              }}</a>
            </zf-info-card>
          }
        }
        @case ('failed') {
          <div class="flex flex-col items-start gap-3">
            <zf-notice kind="error">Não deu para carregar o seu painel agora.</zf-notice>
            <button type="button" zfButton="outline" (click)="panel.load()">Tentar de novo</button>
          </div>
        }
        @default {
          <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
        }
      }
    </zf-professional-shell>
  `,
})
export class PanelPage {
  protected readonly panel = inject(PanelStore);
  private readonly auth = inject(AuthStore);
  private readonly catalog = inject(CatalogStore);
  private readonly query = toSignal(inject(ActivatedRoute).queryParamMap);
  private readonly now = new Date();

  protected readonly heading = 'm-0 mt-1 text-[17px] tracking-[-0.02em] md:text-xl';
  protected readonly cardAction = 'h-[54px] rounded-[14px] text-base';
  protected readonly service = serviceText;
  protected readonly place = placeText;
  protected readonly schedule = scheduleText;
  protected readonly day = offeredDay;
  protected readonly money = formatMoney;
  protected readonly withdrawn =
    inject(Router).currentNavigation()?.extras.state?.['withdrawn'] === true;

  protected readonly hello = computed(() => {
    const name = firstName(this.auth.user()?.name);
    return name ? `Olá, ${name}` : 'Olá';
  });
  protected readonly showsSent = computed(() => this.query()?.get('aba') === SENT_TAB.aba);
  protected readonly tabs = computed(() => [
    {
      label: 'Pedidos novos',
      count: this.panel.orders().length,
      params: {},
      open: !this.showsSent(),
    },
    {
      label: 'Propostas enviadas',
      count: this.panel.sent().length,
      params: SENT_TAB,
      open: this.showsSent(),
    },
  ]);
  protected readonly cities = computed(() => {
    const codes = this.panel.profile()?.cities ?? [];
    const cities = this.catalog.cities().filter(({ code }) => codes.includes(code));
    return cities.length > 0 ? citiesInSentence(cities, 'ou') : 'uma das suas cidades';
  });
  protected readonly waiting = computed(() => {
    const status = this.panel.profile()?.verification.status;
    return status === undefined || status === 'approved' ? null : WAITING[status];
  });

  constructor() {
    if (!this.auth.user()) {
      void this.auth.loadUser();
    }
    void this.catalog.load();
    void this.panel.load();
    const router = inject(Router);
    effect(() => {
      if (this.panel.phase() === 'no-profile') {
        void router.navigateByUrl('/atender', { replaceUrl: true });
      }
    });
  }

  /** "há 12 min · 2 fotos". */
  protected about({ createdAt, photos }: OpenOrder): string {
    const pictures = photos === 0 ? 'sem fotos' : photos === 1 ? '1 foto' : `${photos} fotos`;
    return `${timeAgo(createdAt, this.now)} · ${pictures}`;
  }
}
