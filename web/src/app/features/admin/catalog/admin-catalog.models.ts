import { CatalogCategory, CatalogCity, CatalogService } from '../../../core/catalog/catalog.models';
import { IconName } from '../../../shared/ui/icon/icon';

/** Como o cliente responde: uma opção, várias, um número ou um texto curto. */
export type QuestionKind = 'one' | 'many' | 'number' | 'text';

/** Uma pergunta do pedido, de um serviço ou de todos. */
export interface CatalogQuestion {
  readonly id: string;
  readonly text: string;
  readonly kind: QuestionKind;
  readonly required: boolean;
  /** Vazia quando a resposta é um número ou um texto. */
  readonly options: readonly string[];
}

/** A pergunta que a tela está escrevendo: sem `id`, ainda não existe no servidor. */
export type QuestionDraft = Omit<CatalogQuestion, 'id'> & { readonly id?: string };

export interface AdminService extends CatalogService {
  readonly active: boolean;
  readonly questions: readonly CatalogQuestion[];
}

export interface AdminCategory extends CatalogCategory {
  readonly active: boolean;
  /** Quantos profissionais fazem algum serviço dela. */
  readonly professionals: number;
  readonly services: readonly AdminService[];
}

export interface AdminCity extends CatalogCity {
  readonly active: boolean;
  readonly professionals: number;
}

/** O catálogo inteiro, ligado ou não (GET /api/admin/catalog, e a resposta de toda mudança). */
export interface AdminCatalog {
  readonly categories: readonly AdminCategory[];
  readonly commonQuestions: readonly CatalogQuestion[];
  readonly cities: readonly AdminCity[];
}

/** O que o Admin escreve de uma categoria. */
export interface CategoryInput {
  readonly name: string;
  readonly description: string;
  readonly icon: IconName;
}

/** O que o Admin escreve de um serviço: as perguntas vão sempre todas, na ordem. */
export interface ServiceInput {
  readonly name: string;
  readonly questions: readonly QuestionDraft[];
}

/** Um município da lista oficial do IBGE. */
export interface Municipality {
  readonly ibgeCode: number;
  readonly name: string;
  readonly state: string;
}

/** Os limites da API: a tela avisa antes de mandar. */
export const LIMITS = {
  nameMin: 2,
  nameMax: 60,
  descriptionMax: 140,
  questionMin: 3,
  questionMax: 120,
  optionMax: 40,
  optionsMin: 2,
  optionsMax: 12,
  questionsMax: 10,
} as const;

/** Os ícones de uma categoria, na ordem da tela, com o nome que o leitor de tela diz. */
export const CATEGORY_ICONS: readonly { readonly icon: IconName; readonly label: string }[] = [
  { icon: 'air-conditioner', label: 'Ar-condicionado' },
  { icon: 'toolbox', label: 'Caixa de ferramentas' },
  { icon: 'cleaning', label: 'Balde' },
  { icon: 'bolt', label: 'Raio' },
  { icon: 'faucet', label: 'Torneira' },
  { icon: 'paint-roller', label: 'Rolo de pintura' },
  { icon: 'leaf', label: 'Folha' },
  { icon: 'lock', label: 'Cadeado' },
  { icon: 'truck', label: 'Caminhão' },
  { icon: 'bricks', label: 'Parede de tijolos' },
  { icon: 'window', label: 'Janela' },
  { icon: 'residence', label: 'Casa' },
];

/** Os quatro tipos de resposta, com o que a tela diz de cada um. */
export const QUESTION_KINDS: readonly {
  readonly kind: QuestionKind;
  readonly name: string;
  readonly hint: string;
}[] = [
  { kind: 'one', name: 'Uma escolha', hint: 'Toca em uma opção' },
  { kind: 'many', name: 'Várias escolhas', hint: 'Marca quantas quiser' },
  { kind: 'number', name: 'Número', hint: 'Só números' },
  { kind: 'text', name: 'Texto curto', hint: 'Escreve até 100 letras' },
];

/** Só as perguntas de escolha têm opções. */
export const hasOptions = (kind: QuestionKind): boolean => kind === 'one' || kind === 'many';
