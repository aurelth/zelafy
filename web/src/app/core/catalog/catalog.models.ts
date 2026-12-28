import { IconName } from '../../shared/ui/icon/icon';

/** Um serviço dentro de uma categoria ("Instalação"). O código é estável: é ele que o perfil guarda. */
export interface CatalogService {
  readonly code: string;
  readonly name: string;
}

/** Uma categoria da Home ("Ar-condicionado"), com os serviços dela na ordem da tela. */
export interface CatalogCategory {
  readonly code: string;
  readonly name: string;
  readonly description: string;
  readonly icon: IconName;
  readonly services: readonly CatalogService[];
}

export interface CatalogCity {
  readonly code: string;
  readonly name: string;
  /** A sigla do estado ("SC"). */
  readonly state: string;
}

/** O que o Zelafy oferece agora (GET /api/marketplace/catalog): só o que está ligado no painel. */
export interface PublicCatalog {
  readonly categories: readonly CatalogCategory[];
  readonly cities: readonly CatalogCity[];
}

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
