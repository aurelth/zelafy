/** O que o profissional escolhe no passo 1 do Atender (PUT /api/marketplace/professional-profile). */
export interface ProfessionalProfileInput {
  /** Códigos dos serviços, como a API os escreve ("air-conditioning"). Pelo menos um. */
  readonly services: readonly string[];
  /** Códigos das cidades ("blumenau"). Pelo menos uma. */
  readonly cities: readonly string[];
  /** Texto livre, opcional (pode ir vazio), com até 300 caracteres. */
  readonly about: string;
}

/** O perfil como a API o guardou (GET e PUT /api/marketplace/professional-profile). */
export interface ProfessionalProfile extends ProfessionalProfileInput {
  readonly updatedAt: string;
}
