import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Confirm } from '../../shared/ui/confirm/confirm';
import { Icon } from '../../shared/ui/icon/icon';
import { InfoCard } from '../../shared/ui/info-card/info-card';
import { Notice } from '../../shared/ui/notice/notice';
import { formatMoney } from '../../shared/util/money';
import { formatPhone } from '../../shared/util/phone';
import { offeredDay } from '../orders/offer-texts';
import { OrderFacts } from '../orders/order-facts';
import { addressText, momentText, placeText, serviceText } from '../orders/order-texts';
import { OrderAddress } from '../orders/order.models';
import { PageTop } from '../orders/page-top';
import { cancelledByText } from './job-texts';
import { Job } from './job.models';
import { JobsApi } from './jobs.api';
import { NetAmount, netRows } from './net-amount';
import { JOBS_TAB, LEFT_STATE } from './panel-page';
import { PanelStore } from './panel.store';
import { ProfessionalShell } from './professional-shell';
import { WorkStatusChip } from './work-status-chip';

const PANEL = '/painel';

/**
 * Um serviço contratado, do lado do profissional (desenho aprovado em 2026-12-28): o contato do cliente, o que foi combinado,
 * quanto ele recebe e "Não posso fazer este serviço", com confirmação. Cancelado, o contato e as fotos somem.
 */
@Component({
  selector: 'zf-job-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    Button,
    Confirm,
    Icon,
    InfoCard,
    NetAmount,
    Notice,
    OrderFacts,
    PageTop,
    ProfessionalShell,
    WorkStatusChip,
  ],
  host: { class: 'block' },
  template: `
    <zf-professional-shell>
      <zf-page-top
        back="/painel"
        [params]="tab"
        label="Serviços contratados"
        [title]="title()"
        [text]="moments()"
      >
        @if (job(); as it) {
          <zf-work-status-chip class="md:order-1" [status]="it.summary.status" />
        }
      </zf-page-top>
      @if (job(); as it) {
        @if (it.contact; as contact) {
          <section aria-labelledby="client-title" [class]="card">
            <h2 id="client-title" [class]="heading">Cliente</h2>
            <zf-order-facts [rows]="client()" />
            <div class="mt-4 flex gap-2.5">
              @if (contact.phone; as phone) {
                <a
                  zfButton
                  [href]="'tel:' + phone"
                  class="h-[50px] min-w-0 flex-1 gap-2 rounded-[14px] px-0 font-extrabold"
                >
                  <zf-icon name="phone" [size]="18" />
                  Ligar
                </a>
              }
              <a
                zfButton="outline"
                [href]="map(contact.address)"
                target="_blank"
                rel="noopener noreferrer"
                class="h-[50px] min-w-0 flex-1 gap-2 rounded-[14px] px-0 text-base"
              >
                <zf-icon name="pin" [size]="18" class="max-[359px]:hidden" />
                Abrir no mapa
              </a>
            </div>
          </section>
        } @else {
          <zf-info-card icon="x" [title]="cancelled()">
            O cliente recebe todo o valor de volta, e você não paga nada. O telefone e o endereço
            dele não aparecem mais.
          </zf-info-card>
        }
        <section aria-labelledby="service-title" [class]="card">
          <h2 id="service-title" [class]="heading">O serviço</h2>
          <zf-order-facts [rows]="rows()" [photos]="it.photos" [readPhoto]="readPhoto" />
        </section>
        @if (it.contact) {
          <section aria-labelledby="net-title" [class]="card">
            <h2 id="net-title" [class]="heading">Quanto você recebe</h2>
            <zf-net-amount [rows]="net()" />
            <p class="text-ink-muted m-0 mt-3.5 flex items-start gap-2 text-sm leading-[1.45]">
              <zf-icon name="lock" [size]="18" class="text-link" />
              O cliente já pagou. O valor está guardado no Mercado Pago e é liberado quando ele
              confirmar o serviço.
            </p>
          </section>
          <button
            type="button"
            zfButton="outline"
            class="text-danger h-[54px] w-full rounded-[14px] text-base"
            (click)="asking.set(true)"
          >
            Não posso fazer este serviço
          </button>
        }
      } @else if (failed()) {
        <div class="flex flex-col items-start gap-3">
          <zf-notice kind="error">Não deu para carregar o serviço agora.</zf-notice>
          <button type="button" zfButton="outline" (click)="load()">Tentar de novo</button>
        </div>
      } @else {
        <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando…</p>
      }
    </zf-professional-shell>

    @if (asking()) {
      <zf-confirm
        stacked
        title="Cancelar este serviço?"
        action="Cancelar serviço"
        [busy]="busy()"
        [problem]="problem()"
        (confirmed)="leave()"
        (dismissed)="keep()"
      >
        O cliente é avisado por SMS e recebe todo o valor de volta. O pedido dele volta a receber
        propostas. Cancelamentos repetidos podem levar à revisão do seu cadastro.
      </zf-confirm>
    }
  `,
})
export class JobPage {
  private readonly api = inject(JobsApi);
  private readonly panel = inject(PanelStore);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly tab = JOBS_TAB;
  protected readonly card = 'border-line bg-surface block rounded-[18px] border p-5';
  protected readonly heading = 'm-0 mb-3.5 text-lg leading-[1.3] tracking-[-0.02em]';
  protected readonly job = signal<Job | null>(null);
  protected readonly failed = signal(false);
  protected readonly asking = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly readPhoto = (position: number): Promise<Blob> =>
    this.api.photo(this.id, position);

  protected readonly title = computed(() => {
    const job = this.job();
    return job ? serviceText(job.summary.service) : 'Serviço contratado';
  });
  protected readonly moments = computed(() => {
    const job = this.job();
    return job ? `Contratado em ${momentText(job.hiredAt)}` : null;
  });
  protected readonly cancelled = computed(() => {
    const job = this.job();
    return job?.cancelledAt
      ? `${cancelledByText(job.summary.cancelledBy)} em ${momentText(job.cancelledAt)}`
      : '';
  });
  protected readonly client = computed(() => {
    const job = this.job();
    if (!job?.contact) {
      return [];
    }
    const { address, phone } = job.contact;
    return [
      { name: 'Nome', text: job.client },
      ...(phone ? [{ name: 'Telefone', text: formatPhone(phone) }] : []),
      { name: 'Onde', text: addressText(address) },
    ];
  });
  protected readonly rows = computed(() => {
    const job = this.job();
    return job
      ? [
          { name: 'Quando', text: offeredDay(job.summary) },
          { name: 'O que você combinou', text: job.details },
          ...(job.contact ? [] : [{ name: 'Onde', text: placeText(job.summary) }]),
          ...job.answers.map(({ question, values }) => ({
            name: question,
            text: values.join(', '),
          })),
          { name: 'Descrição', text: job.description },
        ]
      : [];
  });
  protected readonly net = computed(() => {
    const job = this.job();
    return job
      ? [
          { name: 'Valor do serviço', value: formatMoney(job.summary.amountCents) },
          ...netRows(job.summary.amountCents, job.feeCents),
        ]
      : [];
  });

  constructor() {
    void this.panel.load();
    void this.load();
  }

  protected map({ street, number, neighborhood, city, state }: OrderAddress): string {
    const query = `${street}, ${number}, ${neighborhood}, ${city} - ${state}`;
    return `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(query)}`;
  }

  protected async load(): Promise<void> {
    this.failed.set(false);
    try {
      this.job.set(await this.api.get(this.id));
    } catch (error: unknown) {
      if (toProblem(error).status === 404) {
        await this.router.navigateByUrl(PANEL, { replaceUrl: true });
      } else {
        this.failed.set(true);
      }
    }
  }

  protected keep(): void {
    this.asking.set(false);
    this.problem.set(null);
  }

  protected async leave(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.api.leave(this.id);
      await this.router.navigate([PANEL], { queryParams: JOBS_TAB, state: LEFT_STATE });
    } catch {
      this.problem.set('Não conseguimos cancelar agora. Confira sua conexão e tente de novo.');
    } finally {
      this.busy.set(false);
    }
  }
}
