import { HttpErrorResponse } from '@angular/common/http';

/**
 * A resposta de erro da API (ProblemDetails, RFC 9457) já lida: a tela decide pelo `code`, nunca pelo texto.
 * `status` 0 e o código "network" valem para quando nem houve resposta (sem rede, servidor fora do ar).
 */
export interface Problem {
  readonly status: number;
  readonly code: string;
  readonly detail: string | null;
  /** Erros por campo (validação), com o nome do campo como a API manda, sem mexer na caixa. */
  readonly errors: Readonly<Record<string, readonly string[]>>;
  readonly retryAfterSeconds: number | null;
  readonly attemptsLeft: number | null;
}

export const NETWORK_PROBLEM_CODE = 'network';

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

const numberOrNull = (value: unknown): number | null =>
  typeof value === 'number' && Number.isFinite(value) ? value : null;

function readErrors(value: unknown): Record<string, readonly string[]> {
  if (!isRecord(value)) {
    return {};
  }
  const errors: Record<string, readonly string[]> = {};
  for (const [field, messages] of Object.entries(value)) {
    if (Array.isArray(messages)) {
      errors[field] = messages.filter((message): message is string => typeof message === 'string');
    }
  }
  return errors;
}

/** O Retry-After em segundos (o cabeçalho também pode vir como data; essa forma a API não usa). */
function readRetryAfterHeader(error: HttpErrorResponse): number | null {
  const header = error.headers.get('Retry-After');
  if (header === null || !/^\d+$/.test(header.trim())) {
    return null;
  }
  return Number(header.trim());
}

/** Lê qualquer erro de uma chamada à API. Nunca lança: o que não se entende vira um problema genérico. */
export function toProblem(error: unknown): Problem {
  if (!(error instanceof HttpErrorResponse)) {
    return emptyProblem(0, NETWORK_PROBLEM_CODE);
  }
  if (error.status === 0) {
    return emptyProblem(0, NETWORK_PROBLEM_CODE);
  }

  const body: unknown = error.error;
  if (!isRecord(body) || typeof body['code'] !== 'string') {
    // Uma resposta que não é nossa (página de erro de um proxy, por exemplo).
    return {
      ...emptyProblem(error.status, `http.${error.status}`),
      retryAfterSeconds: readRetryAfterHeader(error),
    };
  }

  return {
    status: error.status,
    code: body['code'],
    detail: typeof body['detail'] === 'string' ? body['detail'] : null,
    errors: readErrors(body['errors']),
    retryAfterSeconds: numberOrNull(body['retryAfterSeconds']) ?? readRetryAfterHeader(error),
    attemptsLeft: numberOrNull(body['attemptsLeft']),
  };
}

function emptyProblem(status: number, code: string): Problem {
  return { status, code, detail: null, errors: {}, retryAfterSeconds: null, attemptsLeft: null };
}

/** Os códigos que as telas tratam (contrato com a API: AuthProblems, MarketplaceProblems e HttpProblemCodes). */
export const ProblemCodes = {
  codeRejected: 'identity.code.rejected',
  codeExpired: 'identity.code.expired',
  waitToResend: 'identity.code.wait_to_resend',
  tooManyRequests: 'identity.code.too_many_requests',
  loginLocked: 'identity.login.locked',
  /** Entrar sem código não vale para esta conta (a do Admin): a tela pede o código por SMS. */
  loginCodeRequired: 'identity.login.code_required',
  sessionInvalid: 'identity.session.invalid',
  profileAlreadyCompleted: 'identity.profile.already_completed',
  nameInvalid: 'identity.name.invalid',
  roleInvalid: 'identity.role.invalid',
  rateLimited: 'http.rate_limited',
  /** O teto de SMS do sistema (hora ou dia) foi atingido, ou há outros envios em andamento: não é culpa de quem pediu. */
  smsLimitReached: 'identity.sms.limit_reached',
  smsBusy: 'identity.sms.busy',
  /** O perfil do profissional ainda não foi salvo (o passo 1 do Atender). */
  professionalProfileNotFound: 'marketplace.professional_profile.not_found',
  /** A foto não é JPG nem PNG (a API confere os bytes do arquivo, não o nome). */
  documentFormatInvalid: 'marketplace.document.format_invalid',
  documentTooLarge: 'marketplace.document.too_large',
  /** Tentou enviar sem os quatro documentos. */
  documentsMissing: 'marketplace.verification.documents_missing',
  /** A verificação está em análise ou aprovada: os documentos não mudam mais. */
  verificationLocked: 'marketplace.verification.locked',
  /** O Admin tentou decidir um cadastro que não está em análise (outra pessoa da equipe decidiu antes). */
  verificationNotInReview: 'marketplace.verification.not_in_review',
  /** O Admin tentou decidir o próprio cadastro de profissional. */
  verificationOwnProfile: 'marketplace.verification.own_profile',
  /** O motivo do pedido de ajuste veio vazio, comprido demais ou com algo que não é texto. */
  verificationNoteInvalid: 'marketplace.verification.note_invalid',
  /** O catálogo do painel: já há outro item com o mesmo nome. */
  categoryNameTaken: 'marketplace.category.name_taken',
  serviceNameTaken: 'marketplace.service.name_taken',
  categoryNameInvalid: 'marketplace.category.name_invalid',
  categoryDescriptionInvalid: 'marketplace.category.description_invalid',
  serviceNameInvalid: 'marketplace.service.name_invalid',
  /** Outra pessoa da equipe pôs a cidade na lista antes. */
  cityAlreadyAdded: 'marketplace.city.already_added',
  /** O CEP não existe. Sem resposta dos serviços de CEP, o erro é outro: aí vale tentar de novo. */
  postalCodeNotFound: 'marketplace.postal_code.not_found',
  /** A cidade foi ligada entre a procura do CEP e o pedido de entrar na lista de espera dela. */
  waitingListCityOpen: 'marketplace.waiting_list.city_open',
  cityNotFound: 'marketplace.city.not_found',
  /** O pedido do cliente: o que mudou no servidor depois que a tela foi preenchida. */
  orderServiceUnavailable: 'marketplace.order.service_unavailable',
  orderAnswersInvalid: 'marketplace.order.answers_invalid',
  orderScheduleInvalid: 'marketplace.order.schedule_invalid',
  orderPhotosInvalid: 'marketplace.order.photos_invalid',
  orderCityNotServed: 'marketplace.order.city_not_served',
  orderTooManyOpen: 'marketplace.order.too_many_open',
  orderNotFound: 'marketplace.order.not_found',
  /** Há telefone, e-mail ou link num texto que os profissionais leem. */
  orderHasContact: 'marketplace.order.contact',
  /** O cadastro do profissional não está aprovado: ele não vê pedidos. */
  professionalNotVerified: 'marketplace.professional.not_verified',
  proposalOrderClosed: 'marketplace.proposal.order_closed',
  proposalAlreadySent: 'marketplace.proposal.already_sent',
  proposalScheduleInvalid: 'marketplace.proposal.schedule_invalid',
  proposalHasContact: 'marketplace.proposal.contact',
  proposalNotFound: 'marketplace.proposal.not_found',
  /** O cliente está pagando a proposta neste momento: espere o prazo do pagamento. */
  proposalBeingPaid: 'marketplace.proposal.being_paid',
  proposalHired: 'marketplace.proposal.hired',
  orderHired: 'marketplace.order.hired',
  /** Não há quem receba o pagamento agora. */
  hireUnavailable: 'marketplace.hire.unavailable',
  payerCpfInvalid: 'marketplace.hire.cpf_invalid',
  payerEmailInvalid: 'marketplace.hire.email_invalid',
  hireNotFound: 'marketplace.hire.not_found',
  /** Faltam menos de 24 horas para o serviço: o cliente não desfaz mais sozinho. */
  hireTooLate: 'marketplace.hire.too_late',
  /** O pedido passou do tamanho que o servidor aceita (413, antes de a API ler a foto). */
  payloadTooLarge: 'http.payload_too_large',
} as const;
