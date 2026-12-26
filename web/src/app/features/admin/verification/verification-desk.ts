import { DestroyRef, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { ProblemCodes, toProblem } from '../../../core/http/problem';
import { mediaQuery, WIDE_QUERY } from '../../../shared/util/media-query';
import { DocumentType } from '../../atender/professional-profile.models';
import { AdminVerificationApi } from './verification.api';
import { endSentence } from './verification-format';
import {
  NOTE_MAX_LENGTH,
  QueueItem,
  QueueStatus,
  VerificationCase,
  VerificationQueue,
} from './verification.models';

/** O que vai em `?aba=` para cada aba (o endereço fala português; a API, não). */
export const TAB_PARAMS: Readonly<Record<QueueStatus, string>> = {
  'in-review': 'fila',
  approved: 'verificados',
  'needs-adjustment': 'ajuste',
};

const TAB_BY_PARAM = new Map<string, QueueStatus>(
  (Object.entries(TAB_PARAMS) as [QueueStatus, string][]).map(([status, param]) => [param, status]),
);

/** Só um id no formato da API vira parte do endereço de uma chamada: o resto do `?cadastro=` é ignorado. */
const USER_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Os quatro itens da conferência, como nos quadros aprovados. Aprovar pede os quatro marcados. */
export const CONFERENCE_ITEMS: readonly string[] = [
  'O nome do documento confere com o do cadastro',
  'Frente e verso estão legíveis e dentro da validade',
  'O rosto da selfie é o do documento, e o documento aparece junto',
  'O comprovante é recente e está no nome da pessoa',
];

/** Os atalhos do pedido de ajuste: o rótulo do botão e a frase que ele escreve no motivo. */
export const ADJUSTMENT_SHORTCUTS: readonly { readonly label: string; readonly text: string }[] = [
  {
    label: 'Foto desfocada',
    text: 'A foto ficou desfocada. Envie de novo com o documento inteiro e bem iluminado.',
  },
  {
    label: 'Documento cortado',
    text: 'O documento aparece cortado na foto. Envie de novo com os quatro cantos à mostra.',
  },
  {
    label: 'Selfie sem o documento',
    text: 'Na selfie o documento não aparece junto do rosto. Envie de novo segurando o documento ao lado do rosto.',
  },
  {
    label: 'Comprovante antigo',
    text: 'O comprovante de residência não é recente. Envie um comprovante atual, no seu nome.',
  },
];

export type Phase = 'loading' | 'ready' | 'failed';
export type CasePhase = 'none' | 'loading' | 'ready' | 'missing' | 'failed';
export type Photo =
  | { readonly state: 'loading' }
  | { readonly state: 'failed' }
  | { readonly state: 'ready'; readonly url: string };
export type Decision = 'approved' | 'adjustment';

const SIXTY_SECONDS = 60_000;

/**
 * O que a tela da Verificação sabe e faz, fora do desenho: a aba e o cadastro abertos vêm do endereço (`?aba=` e
 * `?cadastro=`, então o botão "voltar" do celular volta para a fila), a fila e o cadastro vêm da API, as fotos vêm
 * como bytes com a sessão e viram endereços locais, a conferência de quatro itens libera o Aprovar, e as duas
 * decisões (aprovar, pedir ajuste) falam com a API e levam ao próximo cadastro. Uma instância por tela.
 */
@Injectable()
export class VerificationDesk {
  private readonly api = inject(AdminVerificationApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly wide = mediaQuery(WIDE_QUERY);

  private queueSeq = 0;
  private caseSeq = 0;

  // O endereço.
  private readonly tabState = signal<QueueStatus>('in-review');
  private readonly selectedState = signal<string | null>(null);
  readonly tab = this.tabState.asReadonly();
  readonly selectedId = this.selectedState.asReadonly();
  /** Tela larga (computador): lista e cadastro lado a lado. Estreita: uma coisa de cada vez. */
  readonly isWide = this.wide;

  // A fila.
  private readonly queueState = signal<VerificationQueue | null>(null);
  private readonly queuePhaseState = signal<Phase>('loading');
  /** Os números das três abas da última leitura da fila (nulo antes da primeira). */
  readonly counts = computed(() => this.queueState()?.counts ?? null);
  readonly items = computed<readonly QueueItem[]>(() => this.queueState()?.items ?? []);
  readonly queuePhase = this.queuePhaseState.asReadonly();
  /** O momento que a tela usa para "há 2 dias" e "Mais de 24 h"; renova a cada leitura e a cada minuto. */
  readonly now = signal(new Date());

  // O cadastro aberto.
  private readonly casePhaseState = signal<CasePhase>('none');
  private readonly caseState = signal<VerificationCase | null>(null);
  private readonly photosState = signal<Readonly<Partial<Record<DocumentType, Photo>>>>({});
  readonly casePhase = this.casePhaseState.asReadonly();
  readonly caseData = this.caseState.asReadonly();
  readonly photos = this.photosState.asReadonly();
  /** O documento aberto na janela de zoom, ou nulo com ela fechada. */
  readonly enlarged = signal<DocumentType | null>(null);

  // A conferência e as decisões.
  private readonly checkedState = signal<readonly boolean[]>(CONFERENCE_ITEMS.map(() => false));
  readonly checked = this.checkedState.asReadonly();
  readonly checkedCount = computed(() => this.checkedState().filter(Boolean).length);
  /** Aprovar só vale para cadastro em análise com os quatro itens conferidos. */
  readonly canApprove = computed(
    () =>
      this.caseState()?.status === 'in-review' && this.checkedCount() === CONFERENCE_ITEMS.length,
  );
  /** Só cadastro em análise pode ser decidido (a API recusa o resto com 409). */
  readonly canDecide = computed(() => this.caseState()?.status === 'in-review');

  /** A janela que confirma antes de tirar a foto de perfil, e se a última tentativa falhou. */
  readonly takingDown = signal(false);
  readonly takeDownFailed = signal(false);

  readonly confirming = signal(false);
  readonly adjusting = signal(false);
  readonly note = signal('');
  readonly busy = signal(false);
  /** O que deu errado ao decidir, em português, para o aviso dentro da janela ou do painel. */
  readonly decisionError = signal<string | null>(null);
  /** O erro do campo do motivo (vazio, comprido demais). */
  readonly noteError = signal<string | null>(null);
  /** O aviso de que a decisão foi registrada, no alto da tela; some quando a pessoa escolhe outra coisa. */
  readonly notice = signal<string | null>(null);

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      this.apply(params);
    });

    // Tela larga abre o primeiro cadastro da aba sozinha (os quadros sempre mostram um aberto ao lado da lista).
    effect(() => {
      const first = this.items().at(0);
      const ready = this.queuePhaseState() === 'ready';
      if (this.wide() && ready && first !== undefined && this.selectedState() === null) {
        untracked(() => void this.navigate({ cadastro: first.userId }, true));
      }
    });

    const timer = setInterval(() => {
      this.now.set(new Date());
    }, SIXTY_SECONDS);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
      this.releasePhotos();
    });
  }

  // ---- Endereço -----------------------------------------------------------------------------------------------

  selectTab(tab: QueueStatus): Promise<boolean> {
    this.notice.set(null);
    return this.navigate({ aba: tab === 'in-review' ? null : TAB_PARAMS[tab], cadastro: null });
  }

  select(userId: string): Promise<boolean> {
    this.notice.set(null);
    return this.navigate({ cadastro: userId });
  }

  /** No celular: volta do cadastro para a lista. */
  backToList(): Promise<boolean> {
    return this.navigate({ cadastro: null });
  }

  private navigate(
    queryParams: Record<string, string | null>,
    replaceUrl = false,
  ): Promise<boolean> {
    return this.router.navigate([], {
      relativeTo: this.route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl,
    });
  }

  private apply(params: ParamMap): void {
    const tab = TAB_BY_PARAM.get(params.get('aba') ?? '') ?? 'in-review';
    const rawId = params.get('cadastro');
    const selected = rawId !== null && USER_ID.test(rawId) ? rawId : null;
    const tabChanged = tab !== this.tabState() || this.queueSeq === 0;
    const selectedChanged = selected !== this.selectedState() || this.caseSeq === 0;

    this.tabState.set(tab);
    this.selectedState.set(selected);
    if (tabChanged) {
      this.queueState.set(null);
      void this.loadQueue(tab);
    }
    if (selectedChanged) {
      void this.loadCase(selected);
    }
  }

  // ---- A fila -------------------------------------------------------------------------------------------------

  /** Lê a fila da aba de novo (o botão "Atualizar a fila" e o "Tentar de novo"). */
  reloadQueue(): Promise<void> {
    this.queueState.set(null);
    return this.loadQueue(this.tabState());
  }

  private async loadQueue(tab: QueueStatus, keepList = false): Promise<void> {
    const seq = ++this.queueSeq;
    if (!keepList) {
      this.queuePhaseState.set('loading');
    }
    try {
      const queue = await this.api.list(tab);
      if (seq !== this.queueSeq) {
        return;
      }
      this.queueState.set(queue);
      this.now.set(new Date());
      this.queuePhaseState.set('ready');
    } catch {
      if (seq === this.queueSeq && !keepList) {
        this.queuePhaseState.set('failed');
      }
    }
  }

  // ---- O cadastro ---------------------------------------------------------------------------------------------

  reloadCase(): Promise<void> {
    return this.loadCase(this.selectedState());
  }

  private async loadCase(userId: string | null): Promise<void> {
    const seq = ++this.caseSeq;
    this.releasePhotos();
    this.resetWork();
    this.caseState.set(null);
    if (userId === null) {
      this.casePhaseState.set('none');
      return;
    }
    this.casePhaseState.set('loading');
    try {
      const data = await this.api.get(userId);
      if (seq !== this.caseSeq) {
        return;
      }
      this.caseState.set(data);
      this.casePhaseState.set('ready');
      this.loadPhotos(seq, data);
    } catch (error) {
      if (seq === this.caseSeq) {
        this.casePhaseState.set(toProblem(error).status === 404 ? 'missing' : 'failed');
      }
    }
  }

  /** Zera a conferência, o motivo e as janelas: cada cadastro começa do zero. */
  private resetWork(): void {
    this.checkedState.set(CONFERENCE_ITEMS.map(() => false));
    this.enlarged.set(null);
    this.takingDown.set(false);
    this.confirming.set(false);
    this.adjusting.set(false);
    this.note.set('');
    this.noteError.set(null);
    this.decisionError.set(null);
    this.busy.set(false);
  }

  // ---- As fotos -----------------------------------------------------------------------------------------------

  private loadPhotos(seq: number, data: VerificationCase): void {
    for (const document of data.documents) {
      this.loadPhoto(seq, data.userId, document.type);
    }
  }

  /** Lê de novo a foto que não carregou. */
  retryPhoto(type: DocumentType): void {
    const data = this.caseState();
    if (data !== null) {
      this.loadPhoto(this.caseSeq, data.userId, type);
    }
  }

  private loadPhoto(seq: number, userId: string, type: DocumentType): void {
    this.setPhoto(type, { state: 'loading' });
    this.api.document(userId, type).then(
      (blob) => {
        if (seq !== this.caseSeq) {
          return;
        }
        this.setPhoto(type, { state: 'ready', url: URL.createObjectURL(blob) });
      },
      () => {
        if (seq === this.caseSeq) {
          this.setPhoto(type, { state: 'failed' });
        }
      },
    );
  }

  private setPhoto(type: DocumentType, photo: Photo): void {
    this.photosState.update((photos) => {
      const old = photos[type];
      if (old?.state === 'ready') {
        URL.revokeObjectURL(old.url);
      }
      return { ...photos, [type]: photo };
    });
  }

  private releasePhotos(): void {
    for (const photo of Object.values(this.photosState())) {
      if (photo.state === 'ready') {
        URL.revokeObjectURL(photo.url);
      }
    }
    this.photosState.set({});
  }

  /** "Ampliar": abre a janela de zoom com a foto que já está na tela, sem baixar de novo. */
  openPhoto(type: DocumentType): void {
    if (this.photosState()[type]?.state === 'ready') {
      this.enlarged.set(type);
    }
  }

  closePhoto(): void {
    this.enlarged.set(null);
  }

  // ---- A foto de perfil ---------------------------------------------------------------------------------------

  askTakeDown(): void {
    this.takeDownFailed.set(false);
    this.takingDown.set(true);
  }

  /** Tira a foto de perfil e troca o que está na tela, sem ler tudo de novo (a conferência marcada continua). */
  async takeDownPhoto(): Promise<void> {
    const data = this.caseState();
    if (data === null || this.busy()) {
      return;
    }
    const seq = this.caseSeq;
    this.busy.set(true);
    this.takeDownFailed.set(false);
    try {
      await this.api.takeDownPhoto(data.userId);
    } catch {
      if (seq === this.caseSeq) {
        this.busy.set(false);
        this.takeDownFailed.set(true);
      }
      return;
    }
    this.queueState.update(
      (queue) =>
        queue && {
          ...queue,
          items: queue.items.map((item) =>
            item.userId === data.userId ? { ...item, photoId: null } : item,
          ),
        },
    );
    if (seq === this.caseSeq) {
      this.caseState.set({ ...data, photoId: null });
      this.busy.set(false);
      this.takingDown.set(false);
      this.notice.set(`A foto de perfil de ${data.shortName} foi removida.`);
    }
  }

  // ---- A conferência ------------------------------------------------------------------------------------------

  toggleCheck(index: number): void {
    this.checkedState.update((checked) => checked.map((on, i) => (i === index ? !on : on)));
  }

  // ---- Pedir ajuste -------------------------------------------------------------------------------------------

  openAdjustment(): void {
    this.decisionError.set(null);
    this.noteError.set(null);
    this.adjusting.set(true);
  }

  closeAdjustment(): void {
    this.adjusting.set(false);
    this.note.set('');
    this.noteError.set(null);
    this.decisionError.set(null);
  }

  setNote(text: string): void {
    this.note.set(text);
    this.noteError.set(null);
  }

  /** O atalho escreve a sua frase no fim do motivo, se ela couber nos 300 caracteres. */
  addShortcut(index: number): void {
    const text = ADJUSTMENT_SHORTCUTS[index].text;
    const current = this.note().trim();
    const next = current === '' ? text : `${current} ${text}`;
    if (next.length > NOTE_MAX_LENGTH) {
      this.noteError.set(`Não cabe: o motivo tem no máximo ${NOTE_MAX_LENGTH} caracteres.`);
      return;
    }
    this.note.set(next);
    this.noteError.set(null);
  }

  async sendAdjustment(): Promise<void> {
    const data = this.caseState();
    const note = this.note().trim();
    if (data === null || this.busy()) {
      return;
    }
    if (note === '') {
      this.noteError.set('Escreva o motivo do ajuste.');
      return;
    }
    if (note.length > NOTE_MAX_LENGTH) {
      this.noteError.set(`O motivo tem no máximo ${NOTE_MAX_LENGTH} caracteres.`);
      return;
    }
    await this.decide(data, 'adjustment', () => this.api.requestAdjustment(data.userId, note));
  }

  // ---- Aprovar ------------------------------------------------------------------------------------------------

  /** O botão "Aprovar cadastro": só abre a confirmação, e só com os quatro itens marcados. */
  askApproval(): void {
    if (this.canApprove()) {
      this.decisionError.set(null);
      this.confirming.set(true);
    }
  }

  cancelApproval(): void {
    this.confirming.set(false);
    this.decisionError.set(null);
  }

  async confirmApproval(): Promise<void> {
    const data = this.caseState();
    if (data === null || this.busy() || !this.canApprove()) {
      return;
    }
    await this.decide(data, 'approved', () => this.api.approve(data.userId));
  }

  // ---- A decisão ----------------------------------------------------------------------------------------------

  private async decide(
    data: VerificationCase,
    decision: Decision,
    call: () => Promise<void>,
  ): Promise<void> {
    this.busy.set(true);
    this.decisionError.set(null);
    try {
      await call();
    } catch (error) {
      this.busy.set(false);
      await this.failDecision(toProblem(error).code, toProblem(error).status);
      return;
    }
    this.confirming.set(false);
    this.adjusting.set(false);
    await this.afterDecision(data, decision);
    this.busy.set(false);
  }

  private async failDecision(code: string, status: number): Promise<void> {
    if (code === ProblemCodes.verificationNotInReview) {
      // Outra pessoa da equipe decidiu antes: a tela mostra o que ficou decidido e a fila certa.
      this.confirming.set(false);
      this.adjusting.set(false);
      this.notice.set(
        'Este cadastro já foi decidido por outra pessoa da equipe. A tela foi atualizada.',
      );
      await Promise.all([this.loadQueue(this.tabState(), true), this.reloadCase()]);
      return;
    }
    if (code === ProblemCodes.verificationOwnProfile) {
      this.decisionError.set('Você não pode decidir sobre o seu próprio cadastro.');
    } else if (code === ProblemCodes.verificationNoteInvalid) {
      this.noteError.set('Escreva o motivo, com até 300 caracteres, só com texto.');
    } else if (status === 404) {
      this.decisionError.set('Não encontramos esse cadastro.');
    } else {
      this.decisionError.set('Não deu para enviar agora. Confira a conexão e tente de novo.');
    }
  }

  /** Decidiu: avisa, atualiza os números e leva ao próximo da fila (ou volta à lista, no celular). */
  private async afterDecision(data: VerificationCase, decision: Decision): Promise<void> {
    const name = data.shortName;
    const sms = 'A pessoa vai receber um aviso por SMS.';
    this.notice.set(
      decision === 'approved'
        ? `Cadastro de ${name} aprovado. ${sms}`
        : `${endSentence(`Pedido de ajuste enviado para ${name}`)} ${sms}`,
    );
    const next = this.tabState() === 'in-review' ? this.nextAfter(data.userId) : undefined;
    await this.loadQueue(this.tabState(), true);
    if (next === undefined) {
      await this.reloadCase();
      return;
    }
    await this.navigate({ cadastro: this.wide() ? next : null });
  }

  /** O cadastro que segue ao decidido na lista (ou o que vem antes dele, ou nenhum). */
  private nextAfter(userId: string): string | null | undefined {
    const items = this.items();
    const index = items.findIndex((item) => item.userId === userId);
    if (index < 0) {
      return undefined;
    }
    const after = items.at(index + 1);
    const before = index > 0 ? items.at(index - 1) : undefined;
    return (after ?? before)?.userId ?? null;
  }
}
