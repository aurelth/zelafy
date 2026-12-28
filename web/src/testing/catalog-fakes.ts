import { jest } from '@jest/globals';
import { Provider, computed, signal } from '@angular/core';
import {
  CatalogCategory,
  CatalogCity,
  CatalogQuestion,
  CatalogService,
  PublicCatalog,
} from '../app/core/catalog/catalog.models';
import { CatalogStore } from '../app/core/catalog/catalog.store';
import { AdminCatalog, AdminCategory } from '../app/features/admin/catalog/admin-catalog.models';
import { IconName } from '../app/shared/ui/icon/icon';

const services = (category: string, names: Readonly<Record<string, string>>): CatalogService[] =>
  Object.entries(names).map(([code, name]) => ({ code: `${category}-${code}`, name }));

const category = (
  code: string,
  name: string,
  icon: IconName,
  names: Readonly<Record<string, string>>,
): CatalogCategory => ({
  code,
  name,
  icon,
  description: `O cartão de ${name}.`,
  services: services(code, names),
});

const city = (code: string, name: string): CatalogCity => ({ code, name, state: 'SC' });

/** O catálogo do lançamento, como a API o manda: os códigos são os da migration que o criou. */
export const CATALOG: PublicCatalog = {
  categories: [
    category('air-conditioning', 'Ar-condicionado', 'air-conditioner', {
      installation: 'Instalação',
      cleaning: 'Limpeza',
      maintenance: 'Manutenção',
    }),
    category('general-repairs', 'Reparos gerais', 'toolbox', {
      'furniture-assembly': 'Montagem de móveis',
      'shelves-and-mounts': 'Prateleiras e suportes',
      'small-repairs': 'Pequenos reparos',
    }),
    category('cleaning', 'Limpeza', 'cleaning', {
      home: 'Residencial',
      'post-construction': 'Pós-obra',
      upholstery: 'Estofados',
    }),
    category('electrical', 'Elétrica', 'bolt', {
      'outlets-and-switches': 'Tomadas e interruptores',
      shower: 'Chuveiro',
      'light-fixtures': 'Luminárias',
      panel: 'Quadro de energia',
    }),
    category('plumbing', 'Hidráulica', 'faucet', {
      leaks: 'Vazamentos',
      'taps-and-valves': 'Torneiras e registros',
      unclogging: 'Desentupimentos',
    }),
    category('painting', 'Pintura', 'paint-roller', {
      'walls-and-ceilings': 'Paredes e tetos',
      'doors-and-windows': 'Portas e janelas',
    }),
  ],
  cities: [
    city('blumenau', 'Blumenau'),
    city('florianopolis', 'Florianópolis'),
    city('balneario-camboriu', 'Balneário Camboriú'),
    city('itapema', 'Itapema'),
    city('joinville', 'Joinville'),
    city('itajai', 'Itajaí'),
  ],
};

/** Uma cidade fora de Santa Catarina: com ela na lista, os nomes levam a sigla do estado. */
export const CURITIBA: CatalogCity = { code: 'curitiba', name: 'Curitiba', state: 'PR' };

/** Os códigos de todos os serviços destas categorias, na ordem do catálogo. */
export const servicesOf = (...categories: readonly string[]): readonly string[] =>
  CATALOG.categories
    .filter(({ code }) => categories.includes(code))
    .flatMap((item) => item.services.map((service) => service.code));

type CatalogState = PublicCatalog | 'loading' | 'failed';

export interface CatalogFake {
  readonly provider: Provider;
  readonly load: jest.Mock<() => Promise<boolean>>;
  /** Troca o que o catálogo tem, como uma leitura nova faria. */
  readonly become: (state: CatalogState) => void;
}

/** O CatalogStore trocado por um falso que já tem o catálogo (ou que ainda o espera, ou que falhou). */
export function fakeCatalog(initial: CatalogState = CATALOG): CatalogFake {
  const state = signal<CatalogState>(initial);
  const catalog = computed(() => {
    const now = state();
    return typeof now === 'string' ? null : now;
  });
  const load = jest.fn<() => Promise<boolean>>(() => Promise.resolve(catalog() !== null));
  return {
    provider: {
      provide: CatalogStore,
      useValue: {
        load,
        categories: computed(() => catalog()?.categories ?? []),
        cities: computed(() => catalog()?.cities ?? []),
        ready: computed(() => catalog() !== null),
        failed: computed(() => state() === 'failed'),
      },
    },
    load,
    become: (next) => {
      state.set(next);
    },
  };
}

const POWER: CatalogQuestion = {
  id: 'q-power',
  text: 'Qual é a potência do aparelho?',
  kind: 'one',
  required: true,
  options: ['9.000 BTUs', '12.000 BTUs', 'Não sei'],
};
const HOW_MANY: CatalogQuestion = {
  id: 'q-how-many',
  text: 'Quantos aparelhos?',
  kind: 'number',
  required: true,
  options: [],
};
const PROPERTY: CatalogQuestion = {
  id: 'q-property',
  text: 'Como é o imóvel?',
  kind: 'one',
  required: true,
  options: ['Casa', 'Apartamento', 'Comércio'],
};

const PROFESSIONALS: Readonly<Record<string, number>> = { electrical: 1, painting: 2 };

/**
 * O mesmo catálogo visto pelo painel, com tudo ligado. A Instalação tem duas perguntas próprias, um profissional faz
 * Elétrica, dois fazem Pintura e dois atendem Blumenau.
 */
export const ADMIN_CATALOG: AdminCatalog = {
  categories: CATALOG.categories.map((item) => ({
    ...item,
    active: true,
    professionals: PROFESSIONALS[item.code] ?? 0,
    services: item.services.map((service) => ({
      ...service,
      active: true,
      questions: service.code === 'air-conditioning-installation' ? [POWER, HOW_MANY] : [],
    })),
  })),
  commonQuestions: [PROPERTY],
  cities: CATALOG.cities.map((item) => ({
    ...item,
    active: true,
    professionals: item.code === 'blumenau' ? 2 : 0,
    waiting: 0,
    openingText: `Zelafy: chegamos a ${item.name}!`,
  })),
};

/** O catálogo do painel com uma categoria mudada. */
export const withCategory = (
  code: string,
  change: (category: AdminCategory) => AdminCategory,
): AdminCatalog => ({
  ...ADMIN_CATALOG,
  categories: ADMIN_CATALOG.categories.map((item) => (item.code === code ? change(item) : item)),
});
