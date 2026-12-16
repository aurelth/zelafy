import { Harness } from './login-harness';
import { textOf } from './auth-store-fake';

/** Só o que estes ajudantes usam da tela montada: achar elementos. */
export interface PageQueries {
  readonly $: Harness<unknown>['$'];
  readonly $$: Harness<unknown>['$$'];
}

/** O que as telas de passo e de formulário do app têm em comum: o título, o cabeçalho e o rodapé da web, e nenhuma barra de abas. */
export function expectFormPageChrome(page: PageQueries, title: string): void {
  expect(textOf(page.$('h1')!)).toBe(title);
  expect(page.$('zf-site-header')).not.toBeNull();
  expect(page.$('zf-site-footer')).not.toBeNull();
  expect(page.$('zf-tab-bar')).toBeNull();
}

/**
 * Os dois jeitos de voltar dessas telas, ambos para o mesmo lugar: o botão quadrado do celular e o link com texto da
 * web, cada um escondido no tamanho do outro.
 */
export function expectBackLinks(
  page: PageQueries,
  expected: { href: string; ariaLabel: string; webText: string },
): void {
  const [phone, web] = page.$$<HTMLAnchorElement>('main > div a');

  expect([phone.getAttribute('href'), web.getAttribute('href')]).toEqual([
    expected.href,
    expected.href,
  ]);
  expect([phone.getAttribute('aria-label'), web.getAttribute('aria-label')]).toEqual([
    expected.ariaLabel,
    expected.ariaLabel,
  ]);
  expect(phone.classList.contains('md:hidden')).toBe(true);
  expect(web.classList.contains('hidden')).toBe(true);
  expect(textOf(web)).toBe(expected.webText);
}

/** Manda o envio do formulário como o navegador manda e devolve o evento, para o teste ver se a tela o segurou. */
export async function sendSubmit(
  page: PageQueries & { settle: () => Promise<void> },
): Promise<Event> {
  const event = new Event('submit', { cancelable: true });
  page.$('form')!.dispatchEvent(event);
  await page.settle();
  return event;
}
