import { chosenCategories, cityLabels } from '../../../core/catalog/catalog-texts';
import { formatFileSize } from '../../../shared/util/file-size';
import { AdminCatalog } from '../catalog/admin-catalog.models';
import { CaseDocument } from './verification.models';

/**
 * Datas e textos curtos da tela do Admin, como nos quadros aprovados em 2026-12-17. As horas são sempre as de
 * Brasília (o painel é de quem atende o Brasil; assim o mesmo cadastro mostra a mesma hora em qualquer computador).
 */
export const REVIEW_TIME_ZONE = 'America/Sao_Paulo';

const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
/** A partir de quantos dias "há N dias" dá lugar à data inteira ("em 15/11/2026"). */
const AGO_LIMIT_DAYS = 30;

/** Cadastro esperando há mais de 24 h ganha o selo laranja "Mais de 24 h" (quadros aprovados). */
export const LATE_AFTER_MS = DAY;

const dateFormat = new Intl.DateTimeFormat('pt-BR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  timeZone: REVIEW_TIME_ZONE,
});

const timeFormat = new Intl.DateTimeFormat('pt-BR', {
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
  timeZone: REVIEW_TIME_ZONE,
});

/** "15/12/2026". */
export function formatDate(iso: string): string {
  return dateFormat.format(new Date(iso));
}

/** "15/12/2026 às 14:08". */
export function formatDateTime(iso: string): string {
  const date = new Date(iso);
  return `${dateFormat.format(date)} às ${timeFormat.format(date)}`;
}

/** O dia do calendário de Brasília, como "2026-12-17" (o formato en-CA já vem ano-mês-dia). */
const dayKey = new Intl.DateTimeFormat('en-CA', {
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  timeZone: REVIEW_TIME_ZONE,
});

/** Quantos dias do calendário de Brasília separam as duas datas (ontem às 23h e hoje às 8h: 1 dia). */
function calendarDaysBetween(earlier: Date, later: Date): number {
  const [y1, m1, d1] = dayKey.format(earlier).split('-').map(Number);
  const [y2, m2, d2] = dayKey.format(later).split('-').map(Number);
  return Math.round((Date.UTC(y2, m2 - 1, d2) - Date.UTC(y1, m1 - 1, d1)) / DAY);
}

/**
 * Quanto tempo faz, em português: "agora mesmo", "há 12 min", "há 5 h" (até 24 h corridas), depois pelos dias do
 * calendário de Brasília: "ontem", "há 3 dias" e, a partir de 30 dias, a data ("em 15/11/2026"). Hora no futuro
 * (relógio do computador atrasado) vale como "agora mesmo".
 */
export function timeAgo(iso: string, now: Date): string {
  const elapsed = now.getTime() - new Date(iso).getTime();
  if (elapsed < MINUTE) {
    return 'agora mesmo';
  }
  if (elapsed < HOUR) {
    return `há ${Math.floor(elapsed / MINUTE)} min`;
  }
  if (elapsed < DAY) {
    return `há ${Math.floor(elapsed / HOUR)} h`;
  }
  const days = calendarDaysBetween(new Date(iso), now);
  if (days === 1) {
    return 'ontem';
  }
  return days < AGO_LIMIT_DAYS ? `há ${days} dias` : `em ${formatDate(iso)}`;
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
