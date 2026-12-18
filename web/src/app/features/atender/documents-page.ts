import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Problem, ProblemCodes, toProblem } from '../../core/http/problem';
import { Button } from '../../shared/ui/button/button';
import { Icon } from '../../shared/ui/icon/icon';
import { Notice } from '../../shared/ui/notice/notice';
import { SiteFooter } from '../../shared/ui/site-footer/site-footer';
import { SiteHeader } from '../../shared/ui/site-header/site-header';
import { DOCUMENT_MAX_BYTES, DOCUMENT_SLOTS, DOCUMENT_TYPES_ACCEPTED } from './atender-catalog';
import { DocumentBusy, DocumentCard } from './document-card';
import { ProfessionalProfileApi } from './professional-profile.api';
import { DocumentType, Verification, VerificationDocument } from './professional-profile.models';

type Phase = 'loading' | 'ready' | 'failed';
type Sent = Readonly<Partial<Record<DocumentType, VerificationDocument>>>;
type Busy = Readonly<Partial<Record<DocumentType, DocumentBusy>>>;
type Problems = Readonly<Partial<Record<DocumentType, string>>>;

const STEP_ONE = '/atender';
const PROFILE = '/perfil';

const WRONG_FORMAT = 'Envie uma foto em JPG ou PNG.';
const TOO_LARGE = 'A foto passa de 10 MB. Envie uma menor.';
const TOO_MANY = 'Muitos envios em pouco tempo. Espere alguns minutos e tente de novo.';
const MISSING = 'Faltam documentos. Envie os quatro para continuar.';
const OFFLINE_UPLOAD = 'Não conseguimos enviar a foto agora. Confira sua conexão e tente de novo.';
const OFFLINE_REMOVE = 'Não conseguimos remover a foto agora. Confira sua conexão e tente de novo.';
const OFFLINE_SUBMIT =
  'Não conseguimos enviar para análise agora. Confira sua conexão e tente de novo.';

/** Uma cópia do mapa com a entrada do documento posta (ou tirada, se o valor for vazio). */
function withEntry<V>(
  record: Readonly<Partial<Record<DocumentType, V>>>,
  type: DocumentType,
  value: V | null | undefined,
): Partial<Record<DocumentType, V>> {
  const next: Partial<Record<DocumentType, V>> = {};
  for (const { type: other } of DOCUMENT_SLOTS) {
    const entry = other === type ? value : record[other];
    if (entry) {
      next[other] = entry;
    }
  }
  return next;
}

/** "Documentos", passo 2 de 2 do Atender (desenho aprovado em 2026-12-15): as quatro fotos e o envio para análise. */
@Component({
  selector: 'zf-documents-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, DocumentCard, Icon, Notice, RouterLink, SiteFooter, SiteHeader],
  host: { class: 'flex min-h-dvh flex-col' },
  template: `
    <zf-site-header />
    <main
      class="mx-auto flex w-full max-w-[768px] flex-1 flex-col px-5 pt-3 pb-6 md:px-6 md:pt-12 md:pb-16"
    >
      <div class="flex items-center gap-3 md:flex-col md:items-start md:gap-5">
        <a
          zfButton="square"
          [routerLink]="stepOne"
          aria-label="Voltar para Atender pelo Zelafy"
          class="md:hidden"
        >
          <zf-icon name="chevron-left" />
        </a>
        <a
          [routerLink]="stepOne"
          aria-label="Voltar para Atender pelo Zelafy"
          class="text-ink-muted hover:text-ink hidden items-center gap-1.5 text-sm leading-[normal] font-bold md:inline-flex"
        >
          <zf-icon name="chevron-left" [size]="18" />
          Atender pelo Zelafy
        </a>
        <h1 class="m-0 text-[22px] leading-[1.15] md:text-4xl md:leading-[1.1]">
          Envie seus documentos
        </h1>
      </div>

      <div class="mt-4 md:mt-5">
        @switch (phase()) {
          @case ('ready') {
            <form class="flex flex-col gap-3.5 md:gap-5" novalidate (submit)="submit($event)">
              <div class="flex flex-col gap-2">
                <div class="flex gap-1.5" aria-hidden="true">
                  <span class="bg-brand h-1.5 flex-1 rounded-[3px]"></span>
                  <span class="bg-brand h-1.5 flex-1 rounded-[3px]"></span>
                </div>
                <span class="text-ink-muted text-[13px] leading-[normal] font-bold">
                  Passo 2 de 2 · documentos
                </span>
              </div>

              <div
                class="bg-surface-soft flex items-start gap-3 rounded-[14px] px-4 py-3.5 text-sm leading-normal"
              >
                <zf-icon name="lock" class="text-link mt-px" />
                <div class="flex min-w-0 flex-col gap-2">
                  <p class="m-0">
                    Usamos seus documentos só para conferir quem você é. Eles não aparecem no seu
                    perfil para os clientes.
                  </p>
                  <p class="m-0">
                    Quem confere é uma pessoa da nossa equipe. Não fazemos comparação facial
                    automática.
                  </p>
                  <a
                    routerLink="/politica-de-privacidade"
                    target="_blank"
                    rel="noopener"
                    class="text-link relative self-start font-bold underline before:absolute before:-inset-y-2.5 before:inset-x-0 before:content-['']"
                  >
                    Veja como tratamos seus dados
                  </a>
                </div>
              </div>

              @for (slot of slots; track slot.type) {
                <zf-document-card
                  [code]="slot.type"
                  [title]="slot.title"
                  [hint]="slot.hint"
                  [document]="sent()[slot.type] ?? null"
                  [busy]="busy()[slot.type] ?? null"
                  [problem]="problems()[slot.type] ?? null"
                  (picked)="upload(slot.type, $event)"
                  (removed)="remove(slot.type)"
                />
              }

              @if (submitProblem(); as text) {
                <zf-notice kind="error">{{ text }}</zf-notice>
              }

              <div class="flex flex-col gap-2.5 md:mt-1 md:flex-row md:gap-3">
                <button
                  zfButton
                  type="submit"
                  class="h-14 rounded-[14px] font-extrabold md:w-auto md:px-7"
                  [attr.aria-busy]="sending() || null"
                >
                  Enviar para análise
                </button>
                <a
                  zfButton="outline"
                  [routerLink]="stepOne"
                  class="hidden h-14 rounded-[14px] text-base md:flex md:w-auto md:px-7"
                >
                  Voltar
                </a>
              </div>
            </form>
          }
          @case ('loading') {
            <p role="status" class="text-ink-muted m-0 text-[15px] leading-[normal]">
              Carregando seus dados…
            </p>
          }
          @default {
            <zf-notice kind="error">Não deu para carregar seus dados agora.</zf-notice>
          }
        }
      </div>
    </main>
    <zf-site-footer />
  `,
})
export class DocumentsPage {
  private readonly api = inject(ProfessionalProfileApi);
  private readonly router = inject(Router);

  protected readonly slots = DOCUMENT_SLOTS;
  protected readonly stepOne = STEP_ONE;

  protected readonly phase = signal<Phase>('loading');
  /** As fotos que a API já tem, por documento. */
  protected readonly sent = signal<Sent>({});
  protected readonly busy = signal<Busy>({});
  protected readonly problems = signal<Problems>({});
  protected readonly submitProblem = signal<string | null>(null);
  protected readonly sending = signal(false);

  private readonly working = computed(() => Object.keys(this.busy()).length > 0);

  constructor() {
    void this.start();
  }

  /**
   * Abre a tela. Sem o passo 1 salvo (a API responde 404) volta ao passo 1; com a verificação já em análise ou
   * aprovada os documentos não mudam mais, então a pessoa vai para o Perfil, onde está o estado.
   */
  private async start(): Promise<void> {
    try {
      const { verification } = await this.api.get();
      if (verification.status === 'in-review' || verification.status === 'approved') {
        await this.router.navigateByUrl(PROFILE);
        return;
      }
      this.sent.set(Object.fromEntries(verification.documents.map((doc) => [doc.type, doc])));
      this.phase.set('ready');
    } catch (error: unknown) {
      if (toProblem(error).status === 404) {
        await this.router.navigateByUrl(STEP_ONE);
        return;
      }
      this.phase.set('failed');
    }
  }

  protected async upload(type: DocumentType, file: File): Promise<void> {
    if (this.busy()[type]) {
      return;
    }
    this.submitProblem.set(null);
    const refusal = this.precheck(file);
    if (refusal) {
      this.setProblem(type, refusal);
      return;
    }
    await this.run(type, 'uploading', () => this.api.uploadDocument(type, file), OFFLINE_UPLOAD);
  }

  protected async remove(type: DocumentType): Promise<void> {
    if (this.busy()[type]) {
      return;
    }
    this.submitProblem.set(null);
    await this.run(type, 'removing', () => this.api.removeDocument(type), OFFLINE_REMOVE);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.sending() || this.working()) {
      return;
    }
    this.submitProblem.set(null);
    if (DOCUMENT_SLOTS.some((slot) => !this.sent()[slot.type])) {
      this.submitProblem.set(MISSING);
      return;
    }

    this.sending.set(true);
    try {
      await this.api.submitVerification();
      await this.router.navigateByUrl(PROFILE);
    } catch (error: unknown) {
      const text = await this.describe(toProblem(error), OFFLINE_SUBMIT);
      this.submitProblem.set(text);
    } finally {
      this.sending.set(false);
    }
  }

  /** A foto só vai se for JPG ou PNG de até 10 MB; a API confere de novo, a tela só poupa a viagem. */
  private precheck(file: File): string | null {
    if (!(DOCUMENT_TYPES_ACCEPTED as readonly string[]).includes(file.type)) {
      return WRONG_FORMAT;
    }
    return file.size > DOCUMENT_MAX_BYTES ? TOO_LARGE : null;
  }

  /**
   * Manda ou tira uma foto. Cada documento anda por conta própria; da resposta só vale a linha do próprio
   * documento, assim uma resposta que chega fora de ordem não apaga a foto de outro cartão.
   */
  private async run(
    type: DocumentType,
    action: DocumentBusy,
    call: () => Promise<Verification>,
    offline: string,
  ): Promise<void> {
    this.setBusy(type, action);
    this.setProblem(type, null);
    try {
      const verification = await call();
      const found = verification.documents.find((doc) => doc.type === type);
      this.sent.update((current) => withEntry(current, type, found));
    } catch (error: unknown) {
      this.setProblem(type, await this.describe(toProblem(error), offline));
    } finally {
      this.setBusy(type, null);
    }
  }

  /**
   * O texto para a pessoa. Dois casos não viram texto: o perfil que sumiu volta ao passo 1 e a verificação que já
   * está em análise leva ao Perfil (devolve null: a tela troca de página).
   */
  private async describe(problem: Problem, offline: string): Promise<string | null> {
    if (problem.code === ProblemCodes.professionalProfileNotFound) {
      await this.router.navigateByUrl(STEP_ONE);
      return null;
    }
    if (problem.code === ProblemCodes.verificationLocked) {
      await this.router.navigateByUrl(PROFILE);
      return null;
    }
    if (problem.code === ProblemCodes.documentFormatInvalid) {
      return WRONG_FORMAT;
    }
    if (
      problem.code === ProblemCodes.documentTooLarge ||
      problem.code === ProblemCodes.payloadTooLarge
    ) {
      return TOO_LARGE;
    }
    if (problem.code === ProblemCodes.documentsMissing) {
      return MISSING;
    }
    return problem.code === ProblemCodes.rateLimited ? TOO_MANY : offline;
  }

  private setBusy(type: DocumentType, action: DocumentBusy | null): void {
    this.busy.update((current) => withEntry(current, type, action));
  }

  private setProblem(type: DocumentType, text: string | null): void {
    this.problems.update((current) => withEntry(current, type, text));
  }
}
