import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

// Os quadros do protótipo medem a largura do CONTEÚDO (max-width de 1180 px, mais 24 px de espaço
// interno de cada lado), e o Tailwind mede a caixa inteira, espaço interno incluído. Por isso a classe
// de largura vale o do quadro mais 48 px quando a coluna tem px-6. O jest não carrega o CSS, então a
// conferência é no texto dos arquivos; se a decisão mudar, mude estes testes junto, com a aprovação do
// Aurel. Medidas de referência no navegador, a 1280 px: coluna do cabeçalho em x=26 com 1228 de largura,
// coluna do Perfil em x=296 com 688. O mesmo vale para a base de crescimento (flex-basis) dos itens da
// Home que têm espaço interno: no quadro o 380 e o 440 não contam o padding, no Tailwind contam, então
// o card escuro do topo usa 428 (380 + 2 x 24) e o card de depoimentos usa 504 (440 + 2 x 32). Com isso
// as colunas ficam em 616 + 524 no topo e em 510 + 614 nos depoimentos, como no quadro.

function source(file: string): string {
  return readFileSync(resolve(process.cwd(), 'src/app', file), 'utf-8');
}

function widths(file: string): string[] {
  return [...source(file).matchAll(/max-w-\[(\d+)px\]/g)].map((match) => match[1]);
}

describe('widths of the page columns', () => {
  it('keeps the site header column at the board width of 1228 px', () => {
    expect(widths('shared/ui/site-header/site-header.ts')).toEqual(['1228']);
  });

  it('keeps the site footer column at the board width of 1228 px', () => {
    expect(widths('shared/ui/site-footer/site-footer.ts')).toEqual(['1228']);
  });

  it('keeps the six Home section columns at 1228 px, and the closing banner at 1132 px', () => {
    const all = widths('features/home/home-web.ts');
    expect(all.filter((width) => width === '1228')).toHaveLength(6);
    expect(all).not.toContain('1180');
    expect(all.filter((width) => width === '1132')).toHaveLength(1);
  });

  it('keeps the padded Home cards with the flex bases that give the board column split', () => {
    const home = source('features/home/home-web.ts');
    expect(home.match(/flex-\[1_1_428px\]/g)).toHaveLength(1);
    expect(home.match(/flex-\[1_1_504px\]/g)).toHaveLength(1);
    expect(home).not.toMatch(/flex-\[1_1_(380|440)px\][^"]*(p-6|px-8)/);
  });

  it('keeps the profile column at the board width of 688 px', () => {
    expect(widths('features/profile/profile-page.ts')).toEqual(['688']);
  });

  it('keeps the edit profile column at the board width of 688 px', () => {
    expect(widths('features/profile/edit-profile-page.ts')).toEqual(['688']);
  });

  it('keeps the atender column at the board width of 768 px', () => {
    expect(widths('features/atender/atender-page.ts')).toEqual(['768']);
  });

  it('keeps the documents column at the board width of 768 px, the same as step 1', () => {
    expect(widths('features/atender/documents-page.ts')).toEqual(['768']);
  });
});
