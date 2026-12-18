import { FaqItem } from '../../shared/ui/faq-list/faq-list';
import { GUARANTEE } from '../../shared/content/guarantee';

/**
 * Os textos da página "Como funciona" (desenho aprovado em 2026-12-12, com a Garantia de 30 dias aprovada em
 * 2026-12-18). Os nomes, os preços, as notas e as distâncias dos desenhos são FICTÍCIOS: a página avisa no
 * rodapé que são dados de exemplo (como no desenho aprovado). A comissão do Zelafy NÃO aparece com número:
 * o repositório é público (regra 15 do Projeto) e o valor ainda passa por revisão.
 */
export const EXAMPLE_NOTE = 'Dados de exemplo: nomes, preços e avaliações são fictícios.';

export const HERO = {
  eyebrow: 'Como funciona',
  lines: ['Serviço combinado.', 'Pagamento protegido.', 'Trabalho bem feito.'],
  text: 'O Zelafy conecta quem precisa de um serviço a profissionais verificados e cuida do que mais preocupa os dois lados: confiança, combinado e pagamento.',
  clientButton: 'Quero contratar um serviço',
  professionalButton: 'Quero oferecer meus serviços',
  note: 'Pedir orçamentos é grátis e sem compromisso',
} as const;

/** O cartão escuro do topo: um serviço de exemplo, do pedido até o valor liberado. */
export const EXAMPLE_SERVICE = {
  title: 'Exemplo de um serviço no Zelafy',
  badge: 'Pagamento protegido',
  initials: 'RP',
  name: 'Rafael P.',
  summary: '4,8 · 86 serviços · Documento verificado',
  price: 'R$ 380',
  steps: [
    { text: 'Pedido enviado com fotos e CEP', done: true },
    { text: 'Orçamento aceito', done: true },
    { text: 'Você paga pelo app e o valor fica guardado', done: true },
    { text: 'O serviço é realizado', done: false },
    { text: 'Você confirma e o valor é liberado', done: false },
  ],
} as const;

export interface Step {
  readonly title: string;
  readonly text: string;
}

export const CLIENT = {
  eyebrow: 'Para quem precisa de um serviço',
  title: 'Peça em minutos. Contrate sem susto.',
  text: 'Você conta o que precisa uma única vez. Profissionais verificados respondem com preço e prazo, e o seu dinheiro só chega a eles quando o serviço estiver certo.',
  steps: [
    {
      title: 'Conte o que você precisa',
      text: 'Escolha o serviço, informe o CEP e envie fotos. Leva poucos minutos e já deixa tudo claro para quem vai orçar.',
    },
    {
      title: 'Compare orçamentos de verdade',
      text: 'Preço, prazo e avaliações lado a lado, de profissionais que passaram pela verificação. Sem ligar para dez pessoas e esperar resposta.',
    },
    {
      title: 'Pague pelo app, com proteção',
      text: 'O valor fica guardado enquanto o serviço acontece. O profissional só recebe quando você confirma que ficou tudo certo.',
    },
    {
      title: 'Combine tudo no mesmo lugar',
      text: 'Mensagens e agenda dentro do app, com tudo registrado. Seu telefone só é compartilhado depois do pagamento.',
    },
    { title: 'Confirme, avalie e fique tranquilo', text: GUARANTEE.clientStep },
  ] as readonly Step[],
  cta: {
    title: 'Pronto para pedir?',
    text: 'Peça orçamentos grátis e compare antes de decidir.',
    button: 'Pedir orçamentos',
  },
} as const;

/** Os quatro compromissos da faixa escura; o ícone do quarto é a estrela das avaliações. */
export const TRUST: readonly { readonly title: string; readonly text: string }[] = [
  {
    title: 'Profissionais verificados',
    text: 'A equipe confere documento e endereço antes de o perfil aparecer na busca.',
  },
  {
    title: 'Pagamento protegido',
    text: 'O valor só é liberado ao profissional depois que você confirma o serviço.',
  },
  { title: 'Garantia Zelafy', text: GUARANTEE.card },
  {
    title: 'Avaliações de quem contratou',
    text: 'Quem já usou o app conta como foi, para você escolher com segurança.',
  },
];

export const PROFESSIONAL = {
  eyebrow: 'Para quem presta serviço',
  title: 'Mais clientes de verdade. Menos correria atrás de pagamento.',
  text: 'Você mostra o seu trabalho, responde pedidos de quem precisa e recebe com segurança. Sem pagar para ver contato e sem correr atrás de calote.',
  steps: [
    {
      title: 'Crie seu perfil e seja verificado',
      text: 'Cadastro pelo celular, documentos conferidos pela equipe e o selo de profissional verificado: o primeiro motivo para o cliente escolher você.',
    },
    {
      title: 'Receba pedidos de quem precisa de você',
      text: 'Pedidos com descrição, fotos e endereço, de clientes perto de você. Você responde com preço e prazo, no seu tempo.',
    },
    {
      title: 'Feche com o pagamento garantido',
      text: 'O cliente paga pelo app antes de você começar e o valor fica guardado. Você trabalha tranquilo, sabendo que vai receber.',
    },
    {
      title: 'Organize visitas e converse pelo app',
      text: 'Agenda, mensagens e combinados de cada pedido no mesmo lugar, tudo registrado se precisar.',
    },
    {
      title: 'Conclua, receba e cresça',
      text: 'Quando o cliente confirma, o valor é liberado para você, com extrato de cada serviço. Boas avaliações trazem mais pedidos.',
    },
  ] as readonly Step[],
  cta: {
    title: 'Pronto para crescer?',
    text: 'Crie seu perfil e comece a receber pedidos de clientes perto de você.',
    button: 'Quero ser profissional Zelafy',
  },
  benefitsTitle: 'O que muda para você',
  benefits: [
    {
      title: 'Sem pagar por contato',
      text: 'Aqui ninguém compra moedas para falar com cliente. O Zelafy só ganha quando você ganha: uma comissão sobre o serviço concluído e pago pelo app.',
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
  ] as readonly Step[],
} as const;

export const FAQ_TITLE = 'Perguntas frequentes';

export const CLIENT_FAQ: readonly FaqItem[] = [
  {
    question: 'Quanto custa pedir orçamentos?',
    answer:
      'Pedir orçamentos é grátis e sem compromisso. Você só paga se escolher um profissional e contratar pelo app.',
  },
  {
    question: 'Como sei que o profissional é de confiança?',
    answer:
      'A equipe do Zelafy confere documento e endereço antes de o perfil aparecer nas buscas, e você vê as avaliações de quem já contratou.',
  },
  {
    question: 'O profissional vê o meu telefone?',
    answer:
      'Só depois do pagamento. Até lá, vocês conversam pelo chat do app, que não permite trocar telefone nem outros contatos.',
  },
  { question: 'E se o serviço não ficar como combinado?', answer: GUARANTEE.clientFaq },
  {
    question: 'Quais serviços posso pedir?',
    answer:
      'Os serviços disponíveis aparecem na hora do pedido, e novas categorias entram aos poucos.',
  },
];

export const PROFESSIONAL_FAQ: readonly FaqItem[] = [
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
    question: 'Quando eu recebo?',
    answer:
      'Depois que o cliente confirma o serviço. O valor aparece no seu extrato dentro do app.',
  },
  { question: 'E se o cliente reclamar do serviço?', answer: GUARANTEE.professionalFaq },
  {
    question: 'Em quais cidades posso atuar?',
    answer:
      'O Zelafy está começando e amplia o atendimento por região aos poucos. Ao criar o seu perfil, você informa onde atende e passa a receber pedidos de clientes dessa área.',
  },
];

export const FINAL_CTA = {
  title: 'Pronto para começar?',
  text: 'Peça orçamentos grátis ou crie o seu perfil de profissional.',
  clientButton: 'Pedir orçamentos',
  professionalButton: 'Quero ser profissional',
} as const;
