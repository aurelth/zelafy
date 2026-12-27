import { GUARANTEE, GUARANTEE_DAYS } from '../../shared/content/guarantee';
import { TitledText } from '../../shared/content/titled-text';
import { citiesInSentence } from '../../core/catalog/catalog-texts';
import { CatalogCity } from '../../core/catalog/catalog.models';
import { FaqItem } from '../../shared/ui/faq-list/faq-list';

/**
 * Os textos da página "Para profissionais" (desenho aprovado em 2026-12-18, com a Garantia de 30 dias). O nome
 * "Seu nome", o pedido e a distância do cartão do topo são EXEMPLOS: a página avisa no rodapé (como nos desenhos).
 * A comissão do Zelafy NÃO aparece com número: o repositório é público (regra 15 do Projeto) e o valor ainda
 * passa por revisão. Os documentos (4 fotos JPG/PNG de até 10 MB) e as cidades seguem o que o cadastro e os
 * Termos dizem hoje.
 */
export const HERO = {
  eyebrow: 'Para profissionais',
  title: 'Mais clientes de verdade. Menos correria atrás de pagamento.',
  text: 'Mostre o seu trabalho, responda pedidos de quem precisa e receba com segurança. Sem pagar para ver contato e sem correr atrás de calote.',
  primaryButton: 'Quero ser profissional Zelafy',
  secondaryButton: 'Ver como começar',
  note: 'Cadastro pelo celular. Você escolhe os serviços e as cidades em que atende.',
} as const;

/** O cartão escuro do topo: como o perfil aparece e como chega um pedido. */
export const EXAMPLE_PROFILE = {
  title: 'Exemplo de perfil no Zelafy',
  badge: 'Profissional verificado',
  initials: 'RP',
  name: 'Seu nome',
  summary: 'Documento e endereço conferidos',
  tags: ['Elétrica', 'Hidráulica', 'Blumenau'],
  requestTitle: 'Novo pedido perto de você',
  request: {
    name: 'Instalação de chuveiro',
    detail: '3,4 km de você · 3 fotos',
    button: 'Enviar orçamento',
  },
} as const;

export const START = {
  eyebrow: 'Como começar',
  title: 'Do cadastro ao primeiro pedido, em quatro passos.',
  steps: [
    {
      title: 'Crie seu perfil',
      text: 'Escolha os serviços e as cidades em que atende e escreva uma apresentação curta, de até 300 caracteres.',
    },
    {
      title: 'Envie seus documentos',
      text: 'Quatro fotos pelo celular: frente e verso do documento, uma selfie segurando o documento e um comprovante de residência.',
    },
    {
      title: 'Aguarde a verificação',
      text: 'A equipe confere e aprova o seu cadastro ou pede um ajuste, com o motivo. Você é avisado por SMS e vê tudo no app.',
    },
    {
      title: 'Receba pedidos e envie orçamentos',
      text: 'Com o perfil aprovado, você aparece nas buscas e responde pedidos de clientes perto de você, com preço e prazo.',
    },
  ] as readonly TitledText[],
  sealNote:
    'O selo “Verificado” mostra que a equipe conferiu os seus documentos. Ele não avalia a qualidade técnica do trabalho: isso vem das avaliações de quem contratou.',
} as const;

export const BENEFITS_TITLE = 'O que muda para você';

export const BENEFITS: readonly TitledText[] = [
  {
    title: 'Sem pagar por contato',
    text: 'Aqui ninguém compra moedas para falar com cliente. O Zelafy só ganha quando você ganha: uma comissão sobre o serviço concluído e pago pelo app.',
  },
  {
    title: 'Pagamento protegido',
    text: 'O cliente paga pelo app antes de você começar e o valor fica guardado. Quando ele confirma o serviço, o valor é liberado para você.',
  },
  {
    title: 'Perfil que vende por você',
    text: 'Cada serviço bem feito vira avaliação e destaque no seu perfil, e o selo de verificado mostra que você é de confiança.',
  },
  {
    title: 'Agenda e recebimentos no celular',
    text: 'Veja visitas, valores e o extrato de cada serviço sem planilha e sem caderninho.',
  },
  {
    title: 'Equipe ao seu lado',
    text: 'Se algo sair do combinado, a equipe Zelafy ajuda a resolver, com a conversa e o pedido registrados no app.',
  },
  {
    title: 'Regras claras para os dois lados',
    text: `Defeito de execução em até ${GUARANTEE_DAYS} dias? Você refaz sem custo para o cliente. Pagar ou combinar por fora tira a proteção e pode levar à suspensão.`,
  },
];

export const FAQ_TITLE = 'Perguntas frequentes';

const CITIES_QUESTION: FaqItem = {
  question: 'Em quais cidades posso atuar?',
  answer:
    'O Zelafy começa por cidades de Santa Catarina e amplia o atendimento por região aos poucos. Ao criar o seu perfil, você informa onde atende.',
};

export const FAQ: readonly FaqItem[] = [
  {
    question: 'Preciso pagar para receber pedidos?',
    answer:
      'Não. Você não paga por contato nem compra moedas. O Zelafy cobra uma comissão só quando o serviço é concluído e pago pelo app.',
  },
  {
    question: 'Quem pode ser profissional?',
    answer:
      'Quem presta serviços e consegue comprovar identidade e endereço. A equipe confere os documentos antes de o seu perfil aparecer nas buscas.',
  },
  {
    question: 'Quais documentos eu preciso enviar?',
    answer:
      'Quatro fotos em JPG ou PNG, de até 10 MB cada: frente e verso do documento de identidade, uma selfie segurando o documento e um comprovante de residência. Eles servem só para conferir quem você é e não aparecem no seu perfil.',
  },
  {
    question: 'Quando eu recebo?',
    answer:
      'Depois que o cliente confirma o serviço. O valor aparece no seu extrato dentro do app.',
  },
  { question: 'E se o cliente reclamar do serviço?', answer: GUARANTEE.professionalFaq },
  CITIES_QUESTION,
  {
    question: 'Posso usar a mesma conta como cliente?',
    answer:
      'Pode. Um celular tem uma só conta, e ela pode ser de cliente e de profissional ao mesmo tempo.',
  },
  {
    question: 'Posso combinar o pagamento por fora?',
    answer:
      'Não. Combinar ou receber por fora um serviço que chegou pelo Zelafy tira a proteção do pagamento e a Garantia Zelafy e pode levar à suspensão do perfil.',
  },
];

/** As mesmas perguntas, com a das cidades citando as que o catálogo tem agora (sem ele, a resposta não cita nenhuma). */
export function professionalFaq(cities: readonly CatalogCity[]): readonly FaqItem[] {
  if (cities.length === 0) {
    return FAQ;
  }
  const answer = `O Zelafy começa por ${citiesInSentence(cities)}, e amplia o atendimento por região aos poucos. Ao criar o seu perfil, você informa onde atende.`;
  return FAQ.map((item) => (item === CITIES_QUESTION ? { ...item, answer } : item));
}

export const FINAL_CTA = {
  title: 'Pronto para receber pedidos?',
  text: 'Crie o seu perfil e envie os documentos pelo celular. Quando a equipe aprovar, os pedidos de clientes perto de você começam a chegar.',
  primaryButton: 'Quero ser profissional Zelafy',
  secondaryButton: 'Ver como funciona',
} as const;
