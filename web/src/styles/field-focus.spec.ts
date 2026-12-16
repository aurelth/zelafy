import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

// O jest não carrega o CSS dos componentes, então a regra "campo sem borda azul no foco" (pedido do
// Aurel, 85ª mensagem) é conferida no texto dos arquivos de estilo. Estes testes caem se alguém trouxer
// a borda azul de volta; se a decisão mudar, mude-os junto, com a aprovação dele.

interface Rule {
  selector: string;
  body: string;
}

function rules(file: string): Rule[] {
  const css = readFileSync(resolve(process.cwd(), 'src', file), 'utf-8')
    .replace(/\/\*[\s\S]*?\*\//g, '')
    .replace(/\/\/.*$/gm, '');
  return [...css.matchAll(/([^{}]+)\{([^{}]*)\}/g)].map((match) => ({
    selector: match[1].trim().replace(/\s+/g, ' '),
    body: match[2],
  }));
}

/** Seletores das regras que pintam borda, anel ou contorno na cor de destaque. */
function accentRings(file: string): string[] {
  return rules(file)
    .filter((rule) => /(border|box-shadow|outline)[^;]*var\(--zf-link\)/.test(rule.body))
    .map((rule) => rule.selector);
}

describe('foco dos campos (sem borda azul)', () => {
  it('o campo de texto não pinta borda nem anel azul no foco', () => {
    expect(accentRings('app/shared/ui/text-field/text-field.scss')).toEqual([]);
  });

  it('as caixas do código não pintam borda nem anel azul na caixa da vez', () => {
    expect(accentRings('app/shared/ui/code-field/code-field.scss')).toEqual([]);
  });

  it('a lista suspensa só mostra o anel azul com o foco do teclado, nunca ao abrir nem na busca', () => {
    const rings = accentRings('app/shared/ui/select/select.scss');

    expect(rings).toContain('.trigger:focus-visible');
    expect(rings.filter((selector) => /open|focus-within/.test(selector))).toEqual([]);
  });

  it('a área de texto não pinta borda nem anel azul no foco', () => {
    expect(accentRings('app/shared/ui/text-area/text-area.scss')).toEqual([]);
  });

  it.each([
    ['option-cards', '.card'],
    ['check-list', '.row'],
  ])(
    'os cartões e as caixas de %s só mostram o contorno azul com o foco do teclado, nunca com o mouse',
    (name, item) => {
      const rings = accentRings(`app/shared/ui/${name}/${name}.scss`);

      expect(rings).toContain(`${item}:has(.check:focus-visible)`);
      expect(rings.filter((selector) => /hover|focus-within|:focus$/.test(selector))).toEqual([]);
    },
  );

  it('a zona de envio da foto só mostra o contorno azul com o foco do teclado; arrastar acende a borda, e o mouse não muda nada', () => {
    const rings = accentRings('app/features/atender/document-card.scss');

    expect(rings).toContain('.zone:has(.file:focus-visible)');
    expect(rings.filter((selector) => /hover|focus-within|:focus$/.test(selector))).toEqual([]);
    expect(rings).toContain('.zone.dragging');
  });

  it('campos de digitar ficam sem contorno azul global (o contorno vira transparente)', () => {
    const found = rules('styles.scss').find(
      (rule) => rule.selector.includes('input') && rule.selector.includes(':focus-visible'),
    );

    expect(found?.selector).toContain('textarea:focus-visible');
    expect(found?.body).toMatch(/outline-color:\s*transparent/);
  });

  it('botões e links continuam com o contorno global de foco do teclado', () => {
    const global = rules('styles.scss').find((rule) => rule.selector === ':focus-visible');

    expect(global?.body).toMatch(/outline:\s*3px solid var\(--zf-link\)/);
  });

  it('no alto contraste do Windows o campo de texto e a busca da lista mostram o foco na borda', () => {
    for (const file of [
      'app/shared/ui/text-field/text-field.scss',
      'app/shared/ui/select/select.scss',
    ]) {
      const forced = rules(file).filter(
        (rule) => rule.selector.includes(':focus-within') && rule.body.includes('Highlight'),
      );

      expect(forced).toHaveLength(1);
    }
  });
});
