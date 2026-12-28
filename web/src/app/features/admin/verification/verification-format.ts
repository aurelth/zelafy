import { chosenCategories, cityLabels } from '../../../core/catalog/catalog-texts';
import { BRASILIA } from '../../../shared/util/calendar-day';
import { formatFileSize } from '../../../shared/util/file-size';
import { formatDate } from '../../../shared/util/time-ago';
import { AdminCatalog } from '../catalog/admin-catalog.models';
import { CaseDocument } from './verification.models';

/**
 * Datas e textos curtos da tela do Admin, como nos quadros aprovados em 2026-12-17. As horas são sempre as de
 * Brasília (o painel é de quem atende o Brasil; assim o mesmo cadastro mostra a mesma hora em qualquer computador).
 */
export const REVIEW_TIME_ZONE = BRASILIA;

const DAY = 24 * 60 * 60_000;

/** Cadastro esperando há mais de 24 h ganha o selo laranja "Mais de 24 h" (quadros aprovados). */
export const LATE_AFTER_MS = DAY;

const timeFormat = new Intl.DateTimeFormat('pt-BR', {
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
  timeZone: REVIEW_TIME_ZONE,
});

/** "15/12/2026 às 14:08". */
export function formatDateTime(iso: string): string {
  return `${formatDate(iso)} às ${timeFormat.format(new Date(iso))}`;
}

/** Esperando há mais de 24 h? Sem data de envio não há como saber: não é atraso. */
export function isLate(submittedAt: string | null, now: Date): boolean {
  return submittedAt !== null && now.getTime() - new Date(submittedAt).getTime() > LATE_AFTER_MS;
}

/** O celular como a API manda ("(47) 9****-1234"), com bolinhas no lugar dos asteriscos. */
export function dotMask(maskedPhone: string): string {
  return maskedPhone.replaceAll('*', '•');
}

/** Os nomes, separados por " · "; um código que o catálogo não conhece aparece como veio, no fim: nada some. */
const joined = (
  labels: readonly string[],
  codes: readonly string[],
  known: readonly { readonly code: string }[],
): string => {
  const strangers = codes.filter((code) => !known.some((item) => item.code === code));
  return [...labels, ...strangers].join(' · ');
};

/**
 * O que a pessoa faz. Na lista da fila, só as categorias ("Elétrica · Hidráulica"); no cadastro aberto (`detailed`), os
 * serviços também, para quem não faz tudo da categoria ("Elétrica: Chuveiro · Pintura").
 */
export function serviceNames(
  catalog: AdminCatalog | null,
  codes: readonly string[],
  detailed = false,
): string {
  const categories = catalog?.categories ?? [];
  return joined(
    chosenCategories(categories, codes).map(({ category, label }) =>
      detailed ? label : category.name,
    ),
    codes,
    categories.flatMap(({ services }) => services),
  );
}

/** Os nomes das cidades ("Blumenau · Itajaí"). */
export function cityNames(catalog: AdminCatalog | null, codes: readonly string[]): string {
  const cities = catalog?.cities ?? [];
  return joined(cityLabels(cities.filter((city) => codes.includes(city.code))), codes, cities);
}

/** O texto com um ponto final só: nomes curtos como "Carlos D." já trazem o ponto do fim da frase. */
export function endSentence(text: string): string {
  return /[.!?]$/.test(text) ? text : `${text}.`;
}

/** "IMG_2041.jpg · 2,4 MB": o arquivo de um documento e o seu tamanho. */
export const documentMeta = (document: CaseDocument): string =>
  `${document.fileName} · ${formatFileSize(document.sizeBytes)}`;
