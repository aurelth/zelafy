import { jest } from '@jest/globals';

/** Os endereços locais das fotos, que o jsdom não tem: `blob:1`, `blob:2`... e a lista dos que ainda não foram soltos. */
export function fakeObjectUrls(): { readonly open: Set<string> } {
  const open = new Set<string>();
  let n = 0;
  URL.createObjectURL = jest.fn(() => {
    const url = `blob:${++n}`;
    open.add(url);
    return url;
  });
  URL.revokeObjectURL = jest.fn((url: string) => {
    open.delete(url);
  });
  return { open };
}
