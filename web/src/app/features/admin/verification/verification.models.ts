import { DocumentType } from '../../atender/professional-profile.models';

/** As três abas da fila, como a API as escreve em `?status=` (a primeira é a que vale quando não se diz nada). */
export type QueueStatus = 'in-review' | 'approved' | 'needs-adjustment';

/** Quantos cadastros há em cada aba (os números dos títulos "Na fila (4)", "Verificados (18)", "Com ajuste (2)"). */
export interface VerificationCounts {
  readonly inReview: number;
  readonly approved: number;
  readonly needsAdjustment: number;
}

/** Uma linha da lista: só o nome curto, os códigos dos serviços e das cidades e as datas. Nunca celular nem documento. */
export interface QueueItem {
  readonly userId: string;
  readonly shortName: string;
  readonly services: readonly string[];
  readonly cities: readonly string[];
  /** Quando a pessoa mandou os documentos (nulo se a API não souber). */
  readonly submittedAt: string | null;
  /** Quando a equipe decidiu (nulo enquanto ninguém decidiu). */
  readonly reviewedAt: string | null;
  /** Qual é a foto de perfil (muda a cada troca), ou nulo sem foto. */
  readonly photoId: string | null;
}

/** GET /api/admin/verifications?status=: a lista da aba (até 100) e os números das três abas. */
export interface VerificationQueue {
  readonly counts: VerificationCounts;
  readonly items: readonly QueueItem[];
}

/** Um documento do cadastro como o painel o lista; a foto em si vem de outra rota, só para quem confere. */
export interface CaseDocument {
  readonly type: DocumentType;
  readonly fileName: string;
  readonly sizeBytes: number;
  readonly contentType: string;
  readonly uploadedAt: string;
}

/** O estado do cadastro que a equipe vê: o mesmo do Perfil, sem `incomplete` na prática (esses nunca chegam à fila). */
export type CaseStatus = 'incomplete' | 'in-review' | 'approved' | 'needs-adjustment';

/** GET /api/admin/verifications/{userId}: o cadastro inteiro, com o celular já mascarado pela API. */
export interface VerificationCase {
  readonly userId: string;
  readonly status: CaseStatus;
  readonly fullName: string;
  readonly shortName: string;
  /** "(47) 9****-1234": os asteriscos viram bolinhas na tela. */
  readonly maskedPhone: string;
  readonly services: readonly string[];
  readonly cities: readonly string[];
  readonly about: string;
  /** O motivo do pedido de ajuste; vazio nos outros estados. Texto puro. */
  readonly note: string;
  readonly submittedAt: string | null;
  readonly reviewedAt: string | null;
  /** O nome curto de quem decidiu, ou nulo se ninguém decidiu ainda. */
  readonly reviewedBy: string | null;
  readonly photoId: string | null;
  readonly documents: readonly CaseDocument[];
}

/** O limite do motivo do ajuste (o mesmo da API: `marketplace.verification.note_invalid`). */
export const NOTE_MAX_LENGTH = 300;
