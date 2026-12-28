import { CatalogCategory, CatalogCity } from '../../core/catalog/catalog.models';
import { chosenCategories, cityLabels } from '../../core/catalog/catalog-texts';
import { Tag } from '../../shared/ui/tag-list/tag-list';

/** O que o profissional faz, uma etiqueta por categoria, com o ícone dela. */
export const serviceTags = (
  categories: readonly CatalogCategory[],
  codes: readonly string[],
): readonly Tag[] =>
  chosenCategories(categories, codes).map(({ category, label }) => ({
    text: label,
    icon: category.icon,
  }));

/** Onde ele atende. */
export const cityTags = (
  cities: readonly CatalogCity[],
  codes: readonly string[],
): readonly Tag[] =>
  cityLabels(cities.filter((city) => codes.includes(city.code))).map((text) => ({
    text,
    icon: 'pin',
  }));
