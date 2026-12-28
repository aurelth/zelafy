import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Button } from '../../../shared/ui/button/button';
import { Icon } from '../../../shared/ui/icon/icon';
import { DOCUMENT_SLOTS } from '../../atender/atender-catalog';
import { AdminCatalogStore } from '../catalog/admin-catalog.store';
import { AdjustForm } from './adjust-form';
import { DocumentTile } from './document-tile';
import { CONFERENCE_ITEMS, VerificationDesk } from './verification-desk';
import {
  cityNames,
  documentMeta,
  dotMask,
  endSentence,
  formatDateTime,
  serviceNames,
} from './verification-format';
import { PersonAvatar, STATUS_CHIPS, StatusChip } from './verification-parts';
import { timeAgo } from '../../../shared/util/time-ago';

/** O aviso do pé do cadastro, dos quadros aprovados: o que fica registrado e o que a tela esconde. */
export const RECORD_NOTE =
  'A decisão fica registrada com data e responsável. O celular aparece mascarado e os documentos só são abertos por quem confere o cadastro.';

const SECTION = 'border-line flex flex-col border-t pt-4';
const HEADING = 'm-0 text-[17px] font-extrabold tracking-[-0.02em]';
const LABEL = 'text-ink-muted text-xs font-bold';
const VALUE = 'text-[15px] leading-[1.4] font-semibold';

/**
 * O cadastro aberto, como nos quadros aprovados em 2026-12-17: quem é e quando enviou, o aviso do estado
 * (aprovado ou "Motivo enviado à pessoa"), a foto de perfil para tirar se for imprópria (2026-12-26), os dados (celular mascarado), as quatro fotos, a conferência de quatro itens
 * e as ações "Aprovar cadastro" e "Pedir ajuste", que só existem enquanto o cadastro está em análise.
 */
@Component({
  selector: 'zf-case-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AdjustForm, Button, DocumentTile, Icon, PersonAvatar, StatusChip],
  host: { class: 'flex flex-col gap-[18px] md:gap-5' },
  template: `
    @let data = desk.caseData();
    @if (data) {
      <div class="flex flex-wrap items-center gap-x-4 gap-y-3.5">
        <zf-person-avatar
          [userId]="data.userId"
          [photoId]="data.photoId"
          [name]="data.shortName"
          [status]="data.status"
          [size]="wide() ? 64 : 56"
        />
        <div class="flex min-w-0 flex-1 flex-col gap-1">
          <h2 class="m-0 text-[22px] font-extrabold tracking-[-0.02em] md:text-2xl">
            {{ data.shortName }}
          </h2>
          @if (sentAgo(); as sent) {
            <span class="text-ink-muted text-[13px] leading-[1.35] md:text-sm md:leading-[1.4]"
              >{{ sent }}<br />{{ sentOn() }}</span
            >
          }
        </div>
        <div class="max-md:basis-full">
          <zf-status-chip [kind]="chip().kind">{{ chip().text }}</zf-status-chip>
        </div>
      </div>

      @if (data.status === 'approved') {
        <div class="bg-verified text-on-verified flex flex-col gap-1.5 rounded-[14px] p-4">
          <span class="text-[13px] font-extrabold">Cadastro aprovado</span>
          <span class="text-[15px] leading-normal"
            >{{ decision() }} O perfil aparece na busca para os clientes.</span
          >
        </div>
      }
      @if (data.status === 'needs-adjustment') {
        <div class="bg-danger-soft flex flex-col gap-2 rounded-[14px] p-4">
          <span class="text-danger text-[13px] font-extrabold">Motivo enviado à pessoa</span>
          <span class="text-[15px] leading-normal whitespace-pre-line">{{ data.note }}</span>
          <span class="text-ink-muted text-[13px] leading-[1.45]"
            >Pedido em {{ decidedOn() }}. Quando a pessoa enviar de novo, o cadastro volta para a
            fila.</span
          >
        </div>
      }

      @if (data.photoId) {
        <section
          class="border-line flex flex-wrap items-center gap-4 border-t pt-4"
          aria-labelledby="case-photo"
        >
          <div class="flex min-w-0 flex-[1_1_220px] flex-col gap-1">
            <h2 id="case-photo" [class]="heading">Foto de perfil</h2>
            <span class="text-ink-muted text-[13px] leading-[1.45]"
              >Os clientes veem esta foto. Remova se for imprópria ou se não mostrar a pessoa.</span
            >
          </div>
          <button
            type="button"
            zfButton="outline"
            class="text-danger px-4"
            (click)="desk.askTakeDown()"
          >
            Remover foto
          </button>
        </section>
      }

      <section [class]="section" aria-labelledby="case-data">
        <h2 id="case-data" [class]="heading">Dados</h2>
        <div class="mt-3.5 grid gap-x-5 gap-y-3.5 md:grid-cols-2 md:gap-y-4">
          <div class="flex min-w-0 flex-col gap-[3px]">
            <span [class]="label">Nome completo</span>
            <span [class]="value">{{ data.fullName }}</span>
          </div>
          <div class="flex min-w-0 flex-col gap-[3px]">
            <span [class]="label">Celular</span>
            <span [class]="value">{{ phone() }}</span>
          </div>
          <div class="flex min-w-0 flex-col gap-[3px]">
            <span [class]="label">Atende em</span>
            <span [class]="value">{{ cities() }}</span>
          </div>
          <div class="flex min-w-0 flex-col gap-[3px]">
            <span [class]="label">Serviços</span>
            <span [class]="value">{{ services() }}</span>
          </div>
          <div class="flex min-w-0 flex-col gap-[3px] md:col-span-2">
            <span [class]="label">Sobre (aparece no perfil público)</span>
            <span [class]="value" class="whitespace-pre-line">{{
              data.about || 'Não escreveu nada.'
            }}</span>
          </div>
        </div>
      </section>

      <section [class]="section" aria-labelledby="case-documents">
        <h2 id="case-documents" [class]="heading">Documentos</h2>
        @if (!wide()) {
          <span class="text-ink-muted mt-1 text-[13px]">Toque na foto para ampliar.</span>
        }
        <div class="mt-3.5 grid grid-cols-2 gap-x-3.5 gap-y-[18px]">
          @for (slot of slots; track slot.type) {
            <zf-document-tile
              [slot]="slot"
              [meta]="metaOf(slot.type)"
              [photo]="desk.photos()[slot.type]"
              [compact]="!wide()"
              (expand)="desk.openPhoto(slot.type)"
              (retry)="desk.retryPhoto(slot.type)"
            />
          }
        </div>
      </section>

      @if (desk.canDecide()) {
        <section [class]="section" aria-labelledby="case-conference">
          <div class="flex items-baseline justify-between gap-3">
            <h2 id="case-conference" [class]="heading">Conferência</h2>
            <span class="text-ink-muted text-[13px]"
              >{{ desk.checkedCount() }} de {{ items.length }} marcados</span
            >
          </div>
          <div role="group" aria-labelledby="case-conference" class="mt-3 flex flex-col gap-3">
            @for (item of items; track item; let i = $index) {
              <label class="flex cursor-pointer items-start gap-3 text-[15px] leading-[1.4]">
                <input
                  type="checkbox"
                  class="peer sr-only"
                  [checked]="desk.checked()[i]"
                  (change)="desk.toggleCheck(i)"
                />
                <span
                  aria-hidden="true"
                  class="peer-focus-visible:outline-link flex size-[22px] flex-none items-center justify-center rounded-md border-2 peer-focus-visible:outline-3 peer-focus-visible:outline-offset-2"
                  [class]="
                    desk.checked()[i]
                      ? 'border-brand bg-brand text-on-brand'
                      : 'border-field-line bg-surface'
                  "
                >
                  @if (desk.checked()[i]) {
                    <zf-icon name="check" [size]="14" [strokeWidth]="3" />
                  }
                </span>
                <span>{{ item }}</span>
              </label>
            }
          </div>
        </section>

        @if (desk.adjusting() && wide()) {
          <section [class]="section" aria-label="Pedir ajuste">
            <zf-adjust-form />
          </section>
        } @else {
          <section [class]="section" aria-label="Decisão">
            <div class="flex flex-col gap-2.5 md:flex-row md:flex-wrap">
              <button
                type="button"
                zfButton="compact"
                class="aria-disabled:bg-surface-soft aria-disabled:text-ink-muted aria-disabled:border-line h-[52px] w-full gap-2 text-[15px] aria-disabled:cursor-not-allowed aria-disabled:border md:h-12 md:w-auto"
                [attr.aria-disabled]="desk.canApprove() ? null : 'true'"
                [attr.aria-describedby]="desk.canApprove() ? null : 'approve-help'"
                (click)="desk.askApproval()"
              >
                <zf-icon name="check" [size]="18" [strokeWidth]="2.2" />
                Aprovar cadastro
              </button>
              <button
                type="button"
                zfButton="outline"
                class="h-[52px] w-full gap-2 md:h-12 md:w-auto"
                (click)="desk.openAdjustment()"
              >
                <zf-icon name="pencil" [size]="18" [strokeWidth]="2.2" />
                Pedir ajuste
              </button>
            </div>
            @if (!desk.canApprove()) {
              <span id="approve-help" class="mt-3 text-[13px] leading-[1.45] font-semibold"
                >Marque os 4 itens da conferência para poder aprovar. Para pedir ajuste não precisa
                marcar nada.</span
              >
            }
            <span class="text-ink-muted mt-3 text-[13px] leading-[1.45]">{{ recordNote }}</span>
          </section>
        }
      } @else {
        <span class="text-ink-muted text-[13px] leading-[1.45]">{{ recordNote }}</span>
      }
    }
  `,
})
export class CaseView {
  protected readonly desk = inject(VerificationDesk);
  protected readonly wide = this.desk.isWide;

  private readonly catalog = inject(AdminCatalogStore);
  protected readonly slots = DOCUMENT_SLOTS;
  protected readonly items = CONFERENCE_ITEMS;
  protected readonly recordNote = RECORD_NOTE;
  protected readonly section = SECTION;
  protected readonly heading = HEADING;
  protected readonly label = LABEL;
  protected readonly value = VALUE;

  protected readonly chip = computed(() => {
    const status = this.desk.caseData()?.status;
    return STATUS_CHIPS[
      status === 'approved' || status === 'needs-adjustment' ? status : 'in-review'
    ];
  });
  protected readonly phone = computed(() => dotMask(this.desk.caseData()?.maskedPhone ?? ''));
  protected readonly services = computed(() =>
    this.catalog.settled()
      ? serviceNames(this.catalog.catalog(), this.desk.caseData()?.services ?? [], true)
      : '',
  );
  protected readonly cities = computed(() =>
    this.catalog.settled()
      ? cityNames(this.catalog.catalog(), this.desk.caseData()?.cities ?? [])
      : '',
  );

  /** "Cadastro enviado há 2 dias" (nulo se a API não mandou a data do envio). */
  protected readonly sentAgo = computed(() => {
    const at = this.desk.caseData()?.submittedAt;
    return at ? `Cadastro enviado ${timeAgo(at, this.desk.now())}` : null;
  });
  protected readonly sentOn = computed(() => {
    const at = this.desk.caseData()?.submittedAt;
    return at ? formatDateTime(at) : '';
  });
  protected readonly decidedOn = computed(() => {
    const at = this.desk.caseData()?.reviewedAt;
    return at ? formatDateTime(at) : '';
  });
  /** "Decisão registrada em 16/12/2026 às 17:02, por Aurel T." (sem "por ..." se a API não disse quem decidiu). */
  protected readonly decision = computed(() => {
    const by = this.desk.caseData()?.reviewedBy;
    const when = `Decisão registrada em ${this.decidedOn()}`;
    return endSentence(by ? `${when}, por ${by}` : when);
  });

  /** "IMG_2041.jpg · 2,4 MB" do documento deste tipo, ou nulo se não foi enviado. */
  protected metaOf(type: string): string | null {
    const document = this.desk.caseData()?.documents.find((d) => d.type === type);
    return document ? documentMeta(document) : null;
  }
}
