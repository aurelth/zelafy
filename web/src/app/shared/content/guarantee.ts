/**
 * A Garantia Zelafy dura 30 dias a contar do serviço concluído (decidido com o Aurel em 2026-12-18, igual à
 * seção 5.4 dos Termos). Os textos que falam dela moram AQUI, num lugar só, para a Home e as páginas "Como
 * funciona" e "Para profissionais" nunca dizerem prazos diferentes. O prazo e as condições valem como texto de
 * lançamento até a revisão do advogado (ver o checklist do Projeto).
 */
export const GUARANTEE_DAYS = 30;

const WHEN = `em até ${GUARANTEE_DAYS} dias depois do serviço`;

export const GUARANTEE = {
  /** O cartão "Garantia Zelafy" (faixa de confiança da Home e da página "Como funciona"). */
  card: `Defeito de execução ${WHEN}? O profissional refaz sem custo.`,
  /** O passo 5 do cliente em "Como funciona". */
  clientStep: `Deu tudo certo? Confirme e libere o valor. Se aparecer defeito de execução ${WHEN}, a Garantia Zelafy faz o profissional refazer sem custo.`,
  /** A pergunta do cliente "E se o serviço não ficar como combinado?". */
  clientFaq: `Avise pelo app. O valor só é liberado depois da sua confirmação. Se aparecer defeito de execução ${WHEN}, a Garantia Zelafy faz o profissional refazer sem custo.`,
  /** A pergunta do profissional "E se o cliente reclamar do serviço?". */
  professionalFaq: `A conversa e o combinado ficam registrados no app, e a equipe Zelafy ajuda a resolver. Se houver defeito de execução ${WHEN}, você refaz sem custo para o cliente, por isso vale caprichar.`,
  /** A pergunta da Home "E se o serviço tiver defeito?". */
  homeFaq: `Se houver defeito de execução ${WHEN}, o profissional refaz sem custo. É a Garantia Zelafy.`,
} as const;
