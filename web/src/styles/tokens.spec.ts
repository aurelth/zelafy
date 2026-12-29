import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { contrastRatio } from '../testing/contrast';

type Tokens = Record<string, string>;

const scss = readFileSync(resolve(process.cwd(), 'src/styles/_tokens.scss'), 'utf-8');

/** Lê as variáveis --zf-* de um bloco do _tokens.scss. */
function readBlock(selector: string): Tokens {
  const start = scss.indexOf(`${selector} {`);
  if (start < 0) throw new Error(`Bloco ${selector} não encontrado em _tokens.scss`);
  const body = scss.slice(scss.indexOf('{', start) + 1, scss.indexOf('}', start));
  const tokens: Tokens = {};
  for (const match of body.matchAll(/--zf-([a-z-]+):\s*(#[0-9a-fA-F]{6})/g)) {
    tokens[match[1]] = match[2].toLowerCase();
  }
  return tokens;
}

const light = readBlock(':root');
const dark: Tokens = { ...light, ...readBlock(":root[data-theme='dark']") };

// Valores do protótipo aprovado (CLAUDE.md, "Referência visual do protótipo") e as cores do
// login aprovadas em 2026-12-12. Mudar um destes é mudar a identidade: precisa de aprovação.
const prototypeLight: Tokens = {
  brand: '#383afe',
  text: '#0c1343',
  panel: '#0c1343',
  'surface-soft': '#ecf1ff',
  page: '#f6f8ff',
  border: '#dce3f7',
  'text-muted': '#565b7e',
  accent: '#ffd028',
  'accent-soft': '#fff1b8',
  'on-accent': '#0c1343',
  // O verde do que foi conferido (aprovado em 2026-12-26); o azul que fazia esse papel virou `info`.
  'verified-bg': '#def2e6',
  'verified-text': '#14632f',
  'info-bg': '#e3e8ff',
  'info-text': '#2b2e9e',
  remove: '#b3261e',
  'on-remove': '#ffffff',
  // O amarelo de quem espera a outra pessoa (aprovado em 2026-12-28).
  'waiting-bg': '#fff1b8',
  'waiting-text': '#5a4200',
  'chip-bg': '#f0f2fa',
  'chip-text': '#3a3f63',
  'on-panel': '#c9d2f5',
  'on-panel-border': '#2a3270',
  surface: '#ffffff',
  error: '#b3261e',
  'field-border': '#7f87b5',
  'disabled-bg': '#dce3f7',
  'panel-raised': '#151c5f',
  'on-link': '#ffffff',
  // A lista suspensa aprovada em 2026-12-15 (canvas "Web · Lista do Serviço").
  placeholder: '#5f6588',
  'option-hover': '#f1f4ff',
  'option-selected': '#ecf1ff',
  'option-selected-text': '#2b2e9e',
  'option-selected-hint': '#565b7e',
  'option-tile': '#ecf1ff',
  'option-tile-selected': '#ffffff',
  // Os estados do Perfil do profissional (aprovados em 2026-12-15 e 2026-12-16): "Falta enviar" em laranja e "Precisa de ajuste".
  attention: '#ff8a3d',
  'attention-soft': '#fff7f0',
  'error-soft': '#fdecea',
  // O painel administrativo (aprovado em 2026-12-17): o item aberto do menu e o texto do selo "Mais de 24 h".
  'panel-active': '#2a3270',
  'late-text': '#8a3a00',
};

const prototypeDark: Tokens = {
  page: '#0c1343',
  surface: '#151c5f',
  'surface-soft': '#1e2772',
  panel: '#070b2d',
  border: '#36408c',
  text: '#f4f6ff',
  'text-muted': '#aeb6e3',
  brand: '#383afe',
  link: '#9ea4ff',
  accent: '#ffd028',
  'verified-bg': '#17503f',
  'verified-text': '#a5ebc0',
  'info-bg': '#262f8f',
  'info-text': '#c9ceff',
  remove: '#b3261e',
  'on-remove': '#ffffff',
  'waiting-bg': '#66500f',
  'waiting-text': '#ffe9a8',
  'chip-bg': '#1f2870',
  'chip-text': '#c9d2f5',
  error: '#ffb4ab',
  'field-border': '#6a74c0',
  'disabled-bg': '#1e2772',
  'panel-raised': '#151c5f',
  'on-link': '#0c1343',
  placeholder: '#a2aadb',
  'option-hover': '#252e80',
  'option-selected': '#303b9a',
  'option-selected-text': '#e4e7ff',
  'option-selected-hint': '#c9d2f5',
  'option-tile': '#2a3270',
  'option-tile-selected': '#151c5f',
  attention: '#ff8a3d',
  'attention-soft': '#3b2417',
  'error-soft': '#4a2030',
  'panel-active': '#2a3270',
  'late-text': '#ffb27a',
};

describe('design tokens', () => {
  it('has the dim background of the confirmation windows, a bit darker in the dark theme', () => {
    expect(scss).toContain('--zf-scrim: rgba(12, 19, 67, 0.55);');
    expect(scss).toContain('--zf-scrim: rgba(3, 5, 24, 0.7);');
  });

  it.each(Object.entries(prototypeLight))('light %s is the prototype value', (name, hex) => {
    expect(light[name]).toBe(hex);
  });

  it.each(Object.entries(prototypeDark))('dark %s is the prototype value', (name, hex) => {
    expect(dark[name]).toBe(hex);
  });

  it('keeps the brand link color in light', () => {
    expect(light['link']).toBe('#383afe');
  });

  it('defines every light token in the dark theme too (own value or inherited on purpose)', () => {
    for (const name of Object.keys(light)) {
      expect(dark[name]).toBeDefined();
    }
  });

  describe.each([
    ['light', light],
    ['dark', dark],
  ] as const)('contrast in the %s theme', (_theme, t) => {
    const ratio = (foreground: string, background: string): number =>
      contrastRatio(t[foreground], t[background]);

    it.each([
      ['text', 'page', 7],
      ['text', 'surface', 7],
      ['text-muted', 'page', 4.5],
      ['text-muted', 'surface', 4.5],
      ['link', 'page', 4.5],
      ['link', 'surface', 4.5],
      ['on-brand', 'brand', 4.5],
      ['on-accent', 'accent', 4.5],
      ['on-accent', 'accent-soft', 4.5],
      ['on-panel', 'panel', 4.5],
      ['verified-text', 'verified-bg', 4.5],
      // "Verificado" escrito direto no cartão dos orçamentos da Home.
      ['verified-text', 'surface', 4.5],
      ['info-text', 'info-bg', 4.5],
      ['waiting-text', 'waiting-bg', 4.5],
      ['chip-text', 'chip-bg', 4.5],
      ['error', 'surface', 4.5],
      ['on-remove', 'remove', 4.5],
      ['error', 'page', 4.5],
      // Bordas de campo: 3:1 contra o cartão onde o campo fica (WCAG 1.4.11).
      ['field-border', 'surface', 3],
      ['text-muted', 'disabled-bg', 4.5],
      ['on-link', 'link', 4.5],
      // A lista suspensa: o texto de cada linha sobre o seu fundo, e o ícone e o visto (3:1, não é texto).
      ['placeholder', 'surface', 4.5],
      ['text', 'option-hover', 7],
      ['text-muted', 'option-hover', 4.5],
      ['option-selected-text', 'option-selected', 7],
      ['option-selected-hint', 'option-selected', 4.5],
      ['link', 'option-selected', 3],
      ['link', 'option-tile', 3],
      ['link', 'option-tile-selected', 3],
      // Os cartões do Perfil: o texto do aviso sobre o laranja e o do erro sobre o fundo rosado. A borda laranja
      // (2:1, abaixo dos 3:1 de um limite sem texto) não carrega sozinha o aviso: o cartão diz "Falta enviar" em texto.
      ['on-accent', 'attention', 4.5],
      ['text', 'attention-soft', 7],
      ['text-muted', 'attention-soft', 4.5],
      ['error', 'error-soft', 4.5],
      ['text', 'error-soft', 7],
      ['text-muted', 'error-soft', 4.5],
      ['attention', 'attention-soft', 2],
      ['attention', 'page', 2],
      // O menu do painel administrativo: o texto claro do item aberto sobre o seu fundo, e o selo "Mais de 24 h".
      ['on-panel', 'panel-active', 4.5],
      ['late-text', 'attention-soft', 4.5],
    ])('%s on %s is at least %f:1', (foreground, background, minimum) => {
      expect(ratio(foreground, background)).toBeGreaterThanOrEqual(minimum);
    });
  });
});
