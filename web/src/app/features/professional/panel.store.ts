import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { AuthStore } from '../../core/auth/auth.store';
import { ProblemCodes, toProblem } from '../../core/http/problem';
import { ProfessionalProfileApi } from '../atender/professional-profile.api';
import { ProfessionalProfile } from '../atender/professional-profile.models';
import { OpenOrder, SentProposal } from './open-order.models';
import { JobSummary } from './job.models';
import { JobsApi } from './jobs.api';
import { OpenOrdersApi } from './open-orders.api';

/**
 * `no-profile`: a pessoa ainda não disse o que faz (o passo 1 do Atender); `waiting`: o cadastro não está aprovado, e não há
 * pedidos para ver.
 */
export type PanelPhase = 'loading' | 'failed' | 'no-profile' | 'waiting' | 'ready';

/** O que o painel do profissional mostra em todas as telas: os pedidos novos, as propostas enviadas e os serviços contratados. */
@Injectable({ providedIn: 'root' })
export class PanelStore {
  private readonly api = inject(OpenOrdersApi);
  private readonly hired = inject(JobsApi);
  private readonly profiles = inject(ProfessionalProfileApi);
  private turn = 0;

  readonly phase = signal<PanelPhase>('loading');
  readonly profile = signal<ProfessionalProfile | null>(null);
  readonly orders = signal<readonly OpenOrder[]>([]);
  readonly sent = signal<readonly SentProposal[]>([]);
  readonly jobs = signal<readonly JobSummary[]>([]);
  readonly newCount = computed(() => (this.phase() === 'ready' ? this.orders().length : 0));

  constructor() {
    const auth = inject(AuthStore);
    // Quem sai da conta não deixa os pedidos dos outros para quem usar o computador depois.
    effect(() => {
      if (auth.status() === 'anonymous') {
        untracked(() => {
          this.clear();
        });
      }
    });
  }

  /** Lê tudo de novo; o que já está na tela fica até a resposta chegar. Nunca lança. */
  async load(): Promise<void> {
    const turn = ++this.turn;
    if (this.phase() !== 'ready') {
      this.phase.set('loading');
    }
    const phase = await this.read(turn);
    if (turn === this.turn) {
      this.phase.set(phase);
    }
  }

  private async read(turn: number): Promise<PanelPhase> {
    try {
      const profile = await this.profiles.get();
      const approved = profile.verification.status === 'approved';
      const [orders, sent, jobs] = approved
        ? await Promise.all([this.api.list(), this.api.sent(), this.hired.list()])
        : [[], [], []];
      if (turn === this.turn) {
        this.profile.set(profile);
        this.orders.set(orders);
        this.sent.set(sent);
        this.jobs.set(jobs);
      }
      return approved ? 'ready' : 'waiting';
    } catch (error: unknown) {
      return toProblem(error).code === ProblemCodes.professionalProfileNotFound
        ? 'no-profile'
        : 'failed';
    }
  }

  private clear(): void {
    this.turn++;
    this.phase.set('loading');
    this.profile.set(null);
    this.orders.set([]);
    this.sent.set([]);
    this.jobs.set([]);
  }
}
