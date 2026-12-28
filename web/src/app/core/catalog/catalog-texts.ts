import { CatalogCity, CatalogService } from './catalog.models';

/** O que estes textos precisam de uma categoria: vale para o catálogo público e para o do painel. */
interface NamedCategory {
  readonly code: string;
  readonly name: string;
  readonly services: readonly CatalogService[];
}

/** O que alguém faz dentro de uma categoria. */
export interface ChosenCategory<T extends NamedCategory> {
  readonly category: T;
  /** Só o nome da categoria se faz tudo; senão, o nome e os serviços ("Elétrica: Chuveiro e Luminárias"). */
  readonly label: string;
}

const list = new Intl.ListFormat('pt-BR', { type: 'conjunction' });
const either = new Intl.ListFormat('pt-BR', { type: 'disjunction' });

/** "Blumenau, Itapema e Itajaí". */
export const joinNames = (names: readonly string[]): string => list.format(names);

/** "Montagem de móveis" no meio de uma frase vira "montagem de móveis"; uma sigla ("TV") fica como está. */
const inSentence = (name: string): string =>
  /^\p{Lu}\p{Lu}/u.test(name) ? name : name.charAt(0).toLocaleLowerCase('pt-BR') + name.slice(1);

/** A linha de apoio da lista do topo da Home: os três primeiros serviços ("Instalação, limpeza e manutenção"). */
export function servicesLine(services: readonly CatalogService[]): string {
  const names = services.slice(0, 3).map((service) => service.name);
  return joinNames(names.map((name, index) => (index === 0 ? name : inSentence(name))));
}

/** As categorias em que a pessoa faz alguma coisa, na ordem do catálogo; um código desconhecido fica de fora. */
export function chosenCategories<T extends NamedCategory>(
  categories: readonly T[],
  codes: readonly string[],
): readonly ChosenCategory<T>[] {
  return categories.flatMap((category) => {
    const chosen = category.services.filter((service) => codes.includes(service.code));
    if (chosen.length === 0) {
      return [];
    }
    const all = chosen.length === category.services.length;
    const names = joinNames(chosen.map((service) => service.name));
    return [{ category, label: all ? category.name : `${category.name}: ${names}` }];
  });
}

const HOME_STATE = 'SC';

/** Todas as cidades ficam em Santa Catarina? Aí o nome basta; fora disso, cada uma leva a sigla do estado. */
export const onlyInSantaCatarina = (cities: readonly CatalogCity[]): boolean =>
  cities.every((city) => city.state === HOME_STATE);

/** O nome de cada cidade para uma lista: com a sigla ("Curitiba, PR") só se houver cidade de fora de Santa Catarina. */
export function cityLabels(cities: readonly CatalogCity[]): readonly string[] {
  const plain = onlyInSantaCatarina(cities);
  return cities.map((city) => (plain ? city.name : `${city.name}, ${city.state}`));
}

/**
 * As cidades no meio de uma frase: "Blumenau e Itajaí" (ou "Blumenau ou Itajaí") ou, com outro estado, "Blumenau (SC) e
 * Curitiba (PR)".
 */
export function citiesInSentence(cities: readonly CatalogCity[], last: 'e' | 'ou' = 'e'): string {
  const plain = onlyInSantaCatarina(cities);
  const names = cities.map((city) => (plain ? city.name : `${city.name} (${city.state})`));
  return (last === 'e' ? list : either).format(names);
}
