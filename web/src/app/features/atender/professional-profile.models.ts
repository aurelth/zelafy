/** O que o profissional escolhe no passo 1 do Atender (PUT /api/marketplace/professional-profile). */
export interface ProfessionalProfileInput {
  /** Códigos dos serviços, como a API os escreve ("air-conditioning"). Pelo menos um. */
  readonly services: readonly string[];
  /** Códigos das cidades ("blumenau"). Pelo menos uma. */
  readonly cities: readonly string[];
  /** Texto livre, opcional (pode ir vazio), com até 300 caracteres. */
  readonly about: string;
}

/** Os quatro documentos do passo 2, com o código que a API usa na rota (`documents/{type}`). */
export type DocumentType = 'id-front' | 'id-back' | 'selfie' | 'proof-of-address';

/**
 * Em que pé está a verificação: `incomplete` (faltam documentos), `in-review` (enviada, a equipe confere),
 * `approved` ou `needs-adjustment` (a equipe pediu um ajuste e deixou o motivo em `note`).
 */
export type VerificationStatus = 'incomplete' | 'in-review' | 'approved' | 'needs-adjustment';

/** Um documento já enviado: só o que a tela mostra (nome, tamanho, quando). A foto em si nunca volta. */
export interface VerificationDocument {
  readonly type: DocumentType;
  readonly fileName: string;
  readonly sizeBytes: number;
  readonly uploadedAt: string;
}

/** A verificação como a API a devolve (no perfil e em cada rota de documentos). */
export interface Verification {
  readonly status: VerificationStatus;
  /** O motivo do ajuste, escrito pela equipe; vazio nos outros estados. Texto puro. */
  readonly note: string;
  readonly documents: readonly VerificationDocument[];
}

/** O perfil como a API o guardou (GET e PUT /api/marketplace/professional-profile). */
export interface ProfessionalProfile extends ProfessionalProfileInput {
  readonly updatedAt: string;
  readonly verification: Verification;
}
