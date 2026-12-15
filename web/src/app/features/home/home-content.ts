import { IconName } from '../../shared/ui/icon/icon';

/**
 * Os textos e os dados de exemplo da Home aprovada em 2026-12-14. Tudo aqui é provisório até existirem
 * serviços, profissionais e preços de verdade: os profissionais, as notas e os valores são FICTÍCIOS
 * e precisam ser trocados por dados reais ou por conteúdo sem números inventados antes de divulgar o
 * endereço (decisão do Aurel em 2026-12-15: a página não leva aviso de dados de exemplo).
 */
export interface ServiceOption {
  readonly name: string;
  readonly description: string;
  /** A linha de apoio curta da lista suspensa do topo (a `description` é a do cartão, mais longa). */
  readonly pickerHint: string;
  readonly hint: string;
  readonly icon: IconName;
}

export const SERVICES: readonly ServiceOption[] = [
  {
    name: 'Ar-condicionado',
    pickerHint: 'Instalação, limpeza e manutenção',
    description: 'Instalação, limpeza e manutenção do aparelho, com o orçamento combinado antes.',
    hint: 'Orçamentos em minutos',
    icon: 'air-conditioner',
  },
  {
    name: 'Reparos gerais',
    pickerHint: 'Montagem e pequenos reparos',
    description: 'Montagem de móveis, prateleiras, suportes de TV e pequenos reparos pela casa.',
    hint: 'Preço tabelado ou proposta',
    icon: 'toolbox',
  },
  {
    name: 'Limpeza',
    pickerHint: 'Residencial, pós-obra e estofados',
    description:
      'Limpeza residencial, pós-obra e de estofados, com o que está incluso combinado antes.',
    hint: 'Preço tabelado ou proposta',
    icon: 'cleaning',
  },
  {
    name: 'Elétrica',
    pickerHint: 'Tomadas, chuveiros e quadro de energia',
    description: 'Tomadas, chuveiros, luminárias e quadro de energia, com segurança.',
    hint: 'Visita com orçamento',
    icon: 'bolt',
  },
  {
    name: 'Hidráulica',
    pickerHint: 'Vazamentos, torneiras e desentupimentos',
    description: 'Vazamentos, torneiras, registros e desentupimentos, com encanador verificado.',
    hint: 'Orçamentos em minutos',
    icon: 'faucet',
  },
  {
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
  summary: '4,8 · 86 serviços · Documento verificado',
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

/** A cor do avatar de cada profissional de exemplo (classes do Tailwind). */
export const AVATAR_TONES = {
  soft: 'bg-surface-soft text-ink',
  accent: 'bg-accent-soft text-on-accent',
  verified: 'bg-verified text-on-verified',
} as const;

export interface ExampleProfessional {
  readonly initials: string;
  readonly name: string;
  readonly area: string;
  readonly distance: string;
  readonly rating: string;
  readonly services: string;
  readonly from: string;
  readonly tone: keyof typeof AVATAR_TONES;
}

export const PROFESSIONALS: readonly ExampleProfessional[] = [
  {
    initials: 'RP',
    name: 'Rafael P.',
    area: 'Elétrica',
    distance: '3,4 km',
    rating: '4,8',
    services: '86 serviços',
    from: 'R$ 150',
    tone: 'soft',
  },
  {
    initials: 'TA',
    name: 'Thiago A.',
    area: 'Limpeza',
    distance: '4,1 km',
    rating: '4,9',
    services: '142 serviços',
    from: 'R$ 120',
    tone: 'accent',
  },
  {
    initials: 'LC',
    name: 'Luciano C.',
    area: 'Ar-condicionado',
    distance: '5,0 km',
    rating: '4,6',
    services: '19 serviços',
    from: 'R$ 380',
    tone: 'verified',
  },
];
