import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AuthStore } from '../../../core/auth/auth.store';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { Notice } from '../../../shared/ui/notice/notice';
import { Overlay } from '../../../shared/ui/overlay/overlay';
import { RemovePhoto } from '../../../shared/ui/remove-photo/remove-photo';
import { DOCUMENT_SLOTS } from '../../atender/atender-catalog';
import { AdjustForm } from './adjust-form';
import { AdminShell } from './admin-shell';
import { ApprovalConfirm } from './approval-confirm';
import { CaseView } from './case-view';
import { PeoplePhotos } from './people-photos';
import { PhotoZoom, ZoomPhoto } from './photo-zoom';
import { QueueList } from './queue-list';
import { TAB_PARAMS, VerificationDesk } from './verification-desk';
import { documentMeta } from './verification-format';
import { AdminWho } from './verification-parts';
import { QueueStatus } from './verification.models';

interface TabView {
  readonly status: QueueStatus;
  readonly id: string;
  readonly label: string;
  readonly count: number | null;
}

interface EmptyView {
  readonly title: string;
  readonly text: string;
  readonly action: string;
}

const EMPTY: Readonly<Record<QueueStatus, EmptyView>> = {
  'in-review': {
    title: 'Nenhum cadastro esperando conferência',
    text: 'Quando um profissional enviar os documentos, ele aparece aqui. Os que já foram decididos ficam nas outras abas.',
    action: 'Atualizar a fila',
  },
  approved: {
    title: 'Nenhum cadastro verificado ainda',
    text: 'Quando você aprovar um cadastro, ele aparece aqui.',
    action: 'Atualizar a lista',
  },
  'needs-adjustment': {
    title: 'Nenhum cadastro com ajuste pedido',
    text: 'Quando você pedir um ajuste, o cadastro fica aqui até a pessoa enviar os documentos de novo.',
    action: 'Atualizar a lista',
  },
};

const TAB_LABELS: Readonly<Record<QueueStatus, string>> = {
  'in-review': 'Na fila',
  approved: 'Verificados',
  'needs-adjustment': 'Com ajuste',
};

const ORDER: readonly QueueStatus[] = ['in-review', 'approved', 'needs-adjustment'];

const CARD = 'bg-surface border-line rounded-[18px] border';

/**
 * A Verificação do Admin (quadros aprovados em 2026-12-17): três abas (na fila, verificados, com ajuste), a lista
 * de cadastros e o cadastro aberto ao lado dela no computador; no celular, a lista e o cadastro são duas telas.
 * Aprovar abre uma janela de confirmação; pedir ajuste abre o motivo (dentro do cadastro no computador, numa folha
 * no celular). Quem decide a entrada é o servidor (a guarda `adminOnly`); aqui só se mostra e se decide.
 */
@Component({
  selector: 'zf-verification-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AdjustForm,
    AdminShell,
    AdminWho,
    ApprovalConfirm,
    Button,
    CaseView,
    Icon,
    Notice,
    NgTemplateOutlet,
    Overlay,
    PhotoZoom,
    QueueList,
    RemovePhoto,
  ],
  providers: [PeoplePhotos, VerificationDesk],
  template: `
    <zf-admin-shell
      [inReview]="desk.counts()?.inReview ?? null"
      [topBar]="wide() || !desk.selectedId()"
      (signOut)="auth.signOut()"
    >
      @if (!wide() && desk.selectedId()) {
        <div class="flex items-center gap-3.5">
          <button
            type="button"
            zfButton="square"
            aria-label="Voltar para a fila"
            (click)="desk.backToList()"
          >
            <zf-icon name="chevron-left" [size]="22" [strokeWidth]="2" />
          </button>
          <h1 class="text-ink-muted m-0 text-base font-bold">Verificação</h1>
        </div>
        <ng-container [ngTemplateOutlet]="noticeTpl" />
        <section aria-label="Cadastro selecionado" [class]="card + ' p-5'">
          <ng-container [ngTemplateOutlet]="detailTpl" />
        </section>
      } @else {
        @if (wide()) {
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div class="flex flex-col gap-1">
              <span class="text-ink-muted text-sm">Painel administrativo</span>
              <h1 class="m-0 text-[32px] font-extrabold tracking-[-0.03em]">
                Verificação de profissionais
              </h1>
            </div>
            <zf-admin-who />
          </div>
        } @else {
          <div class="flex flex-col gap-0.5">
            <span class="text-ink-muted text-sm">Painel administrativo</span>
            <h1 class="m-0 text-[28px] font-extrabold tracking-[-0.03em]">Verificação</h1>
          </div>
        }
        <ng-container [ngTemplateOutlet]="noticeTpl" />

        <div
          role="tablist"
          aria-label="Estado dos cadastros"
          class="flex gap-1.5 md:flex-wrap md:gap-2"
        >
          @for (tab of tabs(); track tab.status) {
            <button
              type="button"
              role="tab"
              [id]="tab.id"
              [attr.aria-selected]="desk.tab() === tab.status"
              [attr.tabindex]="desk.tab() === tab.status ? 0 : -1"
              class="h-10 flex-1 cursor-pointer rounded-[20px] px-2.5 text-[13px] whitespace-nowrap md:flex-none md:px-4 md:text-sm"
              [class]="
                desk.tab() === tab.status
                  ? 'bg-brand text-on-brand font-bold'
                  : 'bg-surface text-ink border-line border font-semibold'
              "
              (click)="desk.selectTab(tab.status)"
              (keydown)="onTabKey($event)"
            >
              {{ tab.label }}
              @if (tab.count !== null) {
                ({{ tab.count }})
              }
            </button>
          }
        </div>

        <div
          role="tabpanel"
          [attr.aria-labelledby]="'tab-' + currentParam()"
          class="flex flex-col gap-4"
        >
          @switch (desk.queuePhase()) {
            @case ('loading') {
              <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando a lista…</p>
            }
            @case ('failed') {
              <div class="flex flex-col items-start gap-3">
                <zf-notice kind="error"
                  >Não foi possível carregar a lista agora. Confira a conexão e tente de
                  novo.</zf-notice
                >
                <button type="button" zfButton="outline" (click)="desk.reloadQueue()">
                  Tentar de novo
                </button>
              </div>
            }
            @default {
              @if (desk.items().length === 0) {
                <section
                  aria-label="Lista vazia"
                  [class]="
                    card +
                    ' flex flex-col items-center gap-3 px-5 py-10 text-center md:gap-3.5 md:px-6 md:py-14'
                  "
                >
                  <span
                    class="bg-surface-soft text-link flex size-[60px] items-center justify-center rounded-[18px] md:size-16"
                    aria-hidden="true"
                  >
                    <zf-icon name="shield" [size]="32" [strokeWidth]="1.8" />
                  </span>
                  <h2 class="m-0 text-xl font-extrabold tracking-[-0.02em] md:text-[22px]">
                    {{ empty().title }}
                  </h2>
                  <p class="text-ink-muted m-0 max-w-[420px] text-sm leading-normal md:text-[15px]">
                    {{ empty().text }}
                  </p>
                  <button
                    type="button"
                    zfButton="outline"
                    class="mt-1.5 h-[52px] w-full gap-2 md:h-12 md:w-auto"
                    (click)="desk.reloadQueue()"
                  >
                    <zf-icon name="refresh" [size]="18" [strokeWidth]="2.2" />
                    {{ empty().action }}
                  </button>
                </section>
              } @else if (wide()) {
                <div class="flex flex-wrap items-start gap-6">
                  <section
                    aria-label="Lista"
                    class="flex max-w-[396px] min-w-0 flex-[1_1_340px] flex-col gap-3"
                  >
                    <zf-queue-list />
                  </section>
                  @if (desk.casePhase() !== 'none') {
                    <section
                      aria-label="Cadastro selecionado"
                      [class]="card + ' min-w-0 flex-[1_1_440px] p-6'"
                    >
                      <ng-container [ngTemplateOutlet]="detailTpl" />
                    </section>
                  }
                </div>
              } @else {
                <zf-queue-list />
              }
            }
          }
        </div>
      }
    </zf-admin-shell>

    <ng-template #noticeTpl>
      @if (desk.notice(); as text) {
        <zf-notice>{{ text }}</zf-notice>
      }
    </ng-template>

    <ng-template #detailTpl>
      @switch (desk.casePhase()) {
        @case ('loading') {
          <p class="text-ink-muted m-0 text-[15px]" role="status">Carregando o cadastro…</p>
        }
        @case ('ready') {
          <zf-case-view />
        }
        @case ('missing') {
          <div class="flex flex-col items-start gap-3">
            <zf-notice kind="error">Não encontramos esse cadastro.</zf-notice>
            <button type="button" zfButton="outline" (click)="desk.backToList()">
              Voltar para a fila
            </button>
          </div>
        }
        @case ('failed') {
          <div class="flex flex-col items-start gap-3">
            <zf-notice kind="error"
              >Não foi possível abrir o cadastro agora. Confira a conexão e tente de
              novo.</zf-notice
            >
            <button type="button" zfButton="outline" (click)="desk.reloadCase()">
              Tentar de novo
            </button>
          </div>
        }
      }
    </ng-template>

    @if (desk.confirming()) {
      <zf-overlay labelledBy="confirm-title" (dismissed)="desk.cancelApproval()">
        <zf-approval-confirm />
      </zf-overlay>
    }
    @if (desk.adjusting() && !wide()) {
      <zf-overlay labelledBy="adjust-title" (dismissed)="desk.closeAdjustment()">
        <zf-adjust-form />
      </zf-overlay>
    }
    @if (desk.takingDown()) {
      <zf-remove-photo
        [title]="'Remover a foto de ' + (desk.caseData()?.shortName ?? '') + '?'"
        [busy]="desk.busy()"
        [failed]="desk.takeDownFailed()"
        (confirmed)="desk.takeDownPhoto()"
        (closed)="desk.takingDown.set(false)"
        >No lugar dela voltam as iniciais do nome. A pessoa vê o aviso em “Editar perfil” e pode
        enviar outra.</zf-remove-photo
      >
    }
    @if (desk.enlarged(); as type) {
      <zf-photo-zoom
        [photos]="zoomPhotos()"
        [current]="type"
        (picked)="desk.enlarged.set($event)"
        (retry)="desk.retryPhoto($event)"
        (closed)="desk.closePhoto()"
      />
    }
  `,
})
export class VerificationPage {
  protected readonly desk = inject(VerificationDesk);
  protected readonly auth = inject(AuthStore);
  protected readonly wide = this.desk.isWide;
  protected readonly card = CARD;

  protected readonly empty = computed(() => EMPTY[this.desk.tab()]);
  protected readonly currentParam = computed(() => TAB_PARAMS[this.desk.tab()]);

  /** Os documentos enviados, na ordem da tela, para a janela de zoom passar de um ao outro. */
  protected readonly zoomPhotos = computed<readonly ZoomPhoto[]>(() => {
    const documents = this.desk.caseData()?.documents ?? [];
    const photos = this.desk.photos();
    return DOCUMENT_SLOTS.flatMap(({ type, title }) => {
      const document = documents.find((d) => d.type === type);
      return document ? [{ type, title, meta: documentMeta(document), photo: photos[type] }] : [];
    });
  });

  protected readonly tabs = computed<readonly TabView[]>(() => {
    const counts = this.desk.counts();
    const numbers: Record<QueueStatus, number | null> = {
      'in-review': counts?.inReview ?? null,
      approved: counts?.approved ?? null,
      'needs-adjustment': counts?.needsAdjustment ?? null,
    };
    return ORDER.map((status) => ({
      status,
      id: `tab-${TAB_PARAMS[status]}`,
      label: TAB_LABELS[status],
      count: numbers[status],
    }));
  });

  /** Setas, Home e End movem entre as abas e abrem a que receber o foco (o jeito de uma lista de abas). */
  protected onTabKey(event: KeyboardEvent): void {
    const keys = ['ArrowLeft', 'ArrowRight', 'Home', 'End'];
    if (!keys.includes(event.key)) {
      return;
    }
    event.preventDefault();
    const current = ORDER.indexOf(this.desk.tab());
    const next =
      event.key === 'Home'
        ? 0
        : event.key === 'End'
          ? ORDER.length - 1
          : (current + (event.key === 'ArrowRight' ? 1 : -1) + ORDER.length) % ORDER.length;
    void this.desk.selectTab(ORDER[next]);
    const tabs = (event.currentTarget as HTMLElement).parentElement?.querySelectorAll<HTMLElement>(
      '[role="tab"]',
    );
    tabs?.item(next).focus();
  }
}
