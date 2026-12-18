import { Router } from '@angular/router';

/** O parâmetro da tela de entrar que diz para onde voltar depois do código ("/entrar?voltar=/admin"). */
export const RETURN_URL_PARAM = 'voltar';

/** Só caminhos daqui mesmo: começam com uma barra só e têm letras, números, hífen, sublinhado e barras. */
const INTERNAL_PATH = /^\/(?!\/)[A-Za-z0-9\-_/]{0,100}$/;

/**
 * O destino pedido na URL, se for seguro: um caminho interno do Zelafy. Qualquer outra coisa (outro site,
 * "//outro.site", "https:...", barra invertida, texto codificado, consulta ou âncora) vira nulo, e a pessoa
 * cai no destino de sempre: a tela de entrar nunca serve de ponte para fora.
 */
export const safeReturnUrl = (value: unknown): string | null =>
  typeof value === 'string' && INTERNAL_PATH.test(value) ? value : null;

/** O "voltar" da URL em que o navegador está agora, já conferido por `safeReturnUrl`, ou nulo. */
export const currentReturnUrl = (router: Router): string | null =>
  safeReturnUrl(router.parseUrl(router.url).queryParams[RETURN_URL_PARAM]);
