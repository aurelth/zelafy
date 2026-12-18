import { IconName } from '../../shared/ui/icon/icon';

/**
 * Os textos e os dados de exemplo da Home (desenho aprovado em 2026-12-14, com os ajustes aprovados em
 * 2026-12-15). Os nomes, os preços e os prazos do "orçamento de exemplo" são FICTÍCIOS e aparecem como
 * ilustração de como o pedido é respondido, nunca como profissionais que já estão na plataforma: por isso não
 * há nota, número de serviços nem distância (decisão do Claude, aprovada pelo Aurel em 2026-12-15). Antes de
 * divulgar o endereço, o cartão de exemplo do topo e a ilustração devem ser revistos (a página não leva aviso
 * de dados de exemplo, decisão do Aurel em 2026-12-15).
 */
export interface ServiceOption {
  /** O código do serviço como a API o escreve (o profissional escolhe por ele no Atender). */
  readonly code: string;
  readonly name: string;
  readonly description: string;
  /** A linha de apoio curta da lista suspensa do topo (a `description` é a do cartão, mais longa). */
  readonly pickerHint: string;
  readonly hint: string;
  readonly icon: IconName;
}

export const SERVICES: readonly ServiceOption[] = [
  {
    code: 'air-conditioning',
    name: 'Ar-condicionado',
    pickerHint: 'Instalação, limpeza e manutenção',
    description: 'Instalação, limpeza e manutenção do aparelho, com o orçamento combinado antes.',
    hint: 'Orçamentos em minutos',
    icon: 'air-conditioner',
  },
  {
    code: 'general-repairs',
    name: 'Reparos gerais',
    pickerHint: 'Montagem e pequenos reparos',
    description: 'Montagem de móveis, prateleiras, suportes de TV e pequenos reparos pela casa.',
    hint: 'Preço tabelado ou proposta',
    icon: 'toolbox',
  },
  {
    code: 'cleaning',
    name: 'Limpeza',
    pickerHint: 'Residencial, pós-obra e estofados',
    description:
      'Limpeza residencial, pós-obra e de estofados, com o que está incluso combinado antes.',
    hint: 'Preço tabelado ou proposta',
    icon: 'cleaning',
  },
  {
    code: 'electrical',
    name: 'Elétrica',
    pickerHint: 'Tomadas, chuveiros e quadro de energia',
    description: 'Tomadas, chuveiros, luminárias e quadro de energia, com segurança.',
    hint: 'Visita com orçamento',
    icon: 'bolt',
  },
  {
    code: 'plumbing',
    name: 'Hidráulica',
    pickerHint: 'Vazamentos, torneiras e desentupimentos',
    description: 'Vazamentos, torneiras, registros e desentupimentos, com encanador verificado.',
    hint: 'Orçamentos em minutos',
    icon: 'faucet',
  },
  {
    code: 'painting',
    name: 'Pintura',
    pickerHint: 'Paredes, tetos e portas',
    description: 'Paredes, tetos e portas, com preparo e acabamento combinados no orçamento.',
    hint: 'Preço tabelado ou proposta',
    icon: 'paint-roller',
  },
];

/** O pedido de exemplo do cartão escuro do topo da web. */
export const EXAMPLE_REQUEST = {
  title: 'Troca de tomadas e luminárias',
  badge: 'Pagamento protegido',
  initials: 'RP',
  name: 'Rafael P.',
  summary: 'Documento verificado',
  price: 'R$ 380',
  steps: [
    { text: 'Você paga pelo app', done: true },
    { text: 'O serviço é realizado', done: false },
    { text: 'Você confirma e o valor é liberado', done: false },
  ],
} as const;

export const HOW_IT_WORKS: readonly { readonly title: string; readonly text: string }[] = [
  {
    title: 'Peça orçamentos',
    text: 'Conte o que precisa, informe o CEP e envie fotos. Profissionais verificados respondem com preço e prazo.',
  },
  {
    title: 'Contrate e pague pelo app',
    text: 'O valor fica retido. O profissional só recebe depois que o serviço é concluído.',
  },
  {
    title: 'Confirme e avalie',
    text: 'Você confirma, o valor é liberado e sua avaliação ajuda os próximos clientes.',
  },
];

/**
 * Os três compromissos da faixa escura. A "Garantia Zelafy" e o "Pagamento protegido" dependem das regras de
 * garantia e de disputa, que ainda são só proposta: o texto não diz prazo nem condição, e deve passar pelo
 * advogado antes do Production.
 */
export const TRUST: readonly { readonly title: string; readonly text: string }[] = [
  {
    title: 'Profissional verificado',
    text: 'Documentos conferidos pela equipe antes de aparecer na busca.',
  },
  {
    title: 'Pagamento protegido',
    text: 'O dinheiro fica guardado até você confirmar o serviço.',
  },
  {
    title: 'Garantia Zelafy',
    text: 'Se o serviço tiver defeito de execução, o profissional refaz sem custo.',
  },
];

/** A cor do avatar de cada orçamento de exemplo (classes do Tailwind). */
export const AVATAR_TONES = {
  soft: 'bg-surface-soft text-ink',
  accent: 'bg-accent-soft text-on-accent',
  verified: 'bg-verified text-on-verified',
} as const;

export interface ExampleQuote {
  readonly initials: string;
  readonly name: string;
  readonly deadline: string;
  readonly price: string;
  readonly tone: keyof typeof AVATAR_TONES;
}

/**
 * "Assim chega o seu orçamento": três respostas ao MESMO pedido, cada uma só com preço e prazo. É uma
 * ilustração do produto, desenhada para NÃO parecer clicável (sem borda de cartão, seta nem hover, base
 * esmaecida) e sem nota, número de serviços ou distância, que afirmariam fatos que ainda não existem.
 */
export const QUOTES = {
  title: 'Assim chega o seu orçamento',
  textWeb:
    'Profissionais verificados respondem ao seu pedido com preço e prazo. Você compara e escolhe quem contratar.',
  textMobile:
    'Profissionais verificados respondem com preço e prazo. Você compara e escolhe quem contratar.',
  points: [
    'Preço e prazo antes de contratar',
    'Você compara e escolhe',
    'Pagamento protegido até você confirmar',
  ] as readonly string[],
  cta: 'Pedir meus orçamentos',
  label:
    'Exemplo de como os orçamentos chegam: três respostas ao mesmo pedido, cada uma com preço e prazo',
  request: 'Troca de tomadas e luminárias',
  items: [
    { initials: 'RP', name: 'Rafael P.', deadline: 'amanhã', price: 'R$ 380', tone: 'soft' },
    { initials: 'MS', name: 'Marcos S.', deadline: '2 dias', price: 'R$ 350', tone: 'accent' },
    { initials: 'DL', name: 'Diego L.', deadline: 'sexta', price: 'R$ 420', tone: 'verified' },
  ] as readonly ExampleQuote[],
};

/**
 * As perguntas frequentes. Só repetem o que já foi aprovado (pagamento protegido, verificação, garantia e a
 * cidade do piloto): falta, de propósito, "quanto custa pedir orçamentos?", porque a cobrança ainda não foi
 * decidida (ver "Pendências" do CLAUDE.md).
 */
export const FAQ: readonly { readonly question: string; readonly answer: string }[] = [
  {
    question: 'Como o meu pagamento fica protegido?',
    answer:
      'Você paga pelo app e o valor fica guardado. O profissional só recebe depois que você confirma o serviço.',
  },
  {
    question: 'Como os profissionais são verificados?',
    answer: 'A equipe confere os documentos de cada profissional antes de ele aparecer na busca.',
  },
  {
    question: 'E se o serviço tiver defeito?',
    answer: 'Se houver defeito de execução, o profissional refaz sem custo. É a Garantia Zelafy.',
  },
  {
    question: 'Em quais cidades o Zelafy funciona?',
    answer:
      'Estamos começando por Blumenau, Florianópolis, Balneário Camboriú, Itapema, Joinville e Itajaí, em Santa Catarina.',
  },
];

/** O bloco que chama quem presta o serviço. O botão leva a "Atender pelo Zelafy" (`/atender`); quem ainda não entrou passa pela tela de entrar e volta para lá. */
export const FOR_PROFESSIONALS = {
  eyebrow: 'Para profissionais',
  title: 'Tem um ofício? Receba pedidos de clientes perto de você.',
  text: 'Faça o cadastro, passe pela verificação da equipe e responda aos pedidos com o seu preço e o seu prazo.',
  button: 'Quero atender pelo Zelafy',
} as const;
